using System.Runtime.Versioning;
using System.Security.Principal;
using Microsoft.Win32;
using Vetrino.Core.Background;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Profiles.Windows;

/// <summary>
/// The user profiles from the ProfileList key of the registry, with the account names translated by Windows
/// itself and the size of each folder. Only reads: no command is run, and nothing is changed or deleted.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProfileSource(ProfileRegistryLayout layout) : IProfileSource
{
    public ProfileList ReadAll() => Read(measure: true, ProfileReadOptions.Default);

    public ProfileList ReadAll(ProfileReadOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Read(measure: true, options);
    }

    /// <summary>One profile, read afresh without measuring its folder (the size is the slow part).</summary>
    public UserProfile? Find(string sid) =>
        Read(measure: false, ProfileReadOptions.Default).Profiles.FirstOrDefault(p => p.Sid.Equals(sid, StringComparison.OrdinalIgnoreCase));

    /// <summary>The folder Windows keeps the profiles in, from the same registry key; <c>null</c> when it cannot be read.</summary>
    public string? ProfilesDirectory
    {
        get
        {
            try
            {
                using var testRoot = layout.MachineTestRoot.Length > 0
                    ? Registry.CurrentUser.OpenSubKey(layout.MachineTestRoot, writable: false)
                    : null;
                var root = layout.MachineTestRoot.Length > 0 ? testRoot : Registry.LocalMachine;
                using var list = root?.OpenSubKey(layout.ProfileListKey, writable: false);
                return list?.GetValue("ProfilesDirectory") is string { Length: > 0 } directory ? directory.Trim() : null;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return null;
            }
        }
    }

    private ProfileList Read(bool measure, ProfileReadOptions options)
    {
        var problems = new List<string>();
        var found = new List<UserProfile>();

        try
        {
            // The shared HKLM key is never disposed here; only the test key that stands for it is.
            using var testRoot = layout.MachineTestRoot.Length > 0
                ? Registry.CurrentUser.OpenSubKey(layout.MachineTestRoot, writable: false)
                : null;
            var root = layout.MachineTestRoot.Length > 0 ? testRoot : Registry.LocalMachine;
            using var list = root?.OpenSubKey(layout.ProfileListKey, writable: false);
            if (list is not null)
            {
                var current = CurrentSid();
                foreach (var sid in list.GetSubKeyNames())
                {
                    options.Cancellation.ThrowIfCancellationRequested();

                    // One profile that cannot be read is reported and skipped; the others are still listed.
                    try
                    {
                        using var key = list.OpenSubKey(sid, writable: false);
                        if (key is not null && ToProfile(sid, key, current) is { } profile)
                        {
                            found.Add(profile);
                        }
                    }
                    catch (Exception ex) when (ex is not (OutOfMemoryException or OperationCanceledException))
                    {
                        problems.Add(Text.Format(TextKeys.ProfilesProblem, $"{sid}: {ex.Message}"));
                    }
                }
            }
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or OperationCanceledException))
        {
            problems.Add(Text.Format(TextKeys.ProfilesProblem, ex.Message));
        }

        if (!measure)
        {
            return new ProfileList(found, problems);
        }

        options.Listed?.Invoke(new ProfileList([.. found], [.. problems]));

        // The folders are measured side by side: the sizes are what takes the time. A gentle read measures fewer at
        // once, each in the background mode of Windows (low processor and disk priority).
        var measured = new UserProfile[found.Count];
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = options.Parallelism, CancellationToken = options.Cancellation };
        Parallel.For(0, found.Count, parallel, i =>
        {
            var profile = found[i];
            if (!profile.FolderExists || profile.IsService)
            {
                measured[i] = profile;
                return;
            }

            using var background = options.Gentle ? BackgroundMode.Enter() : null;
            var size = FolderSize.Measure(profile.Path, layout.SizeBudget, options.Cancellation);
            measured[i] = profile with { SizeBytes = size.Bytes, SizeComplete = size.Complete };
            options.Measured?.Invoke(measured[i]);
        });

        return new ProfileList(measured, problems);
    }

    private static UserProfile? ToProfile(string sid, RegistryKey key, string? currentSid)
    {
        if (key.GetValue("ProfileImagePath") is not string path || string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        path = path.Trim();
        var exists = Directory.Exists(path);

        // The last time the profile was loaded or unloaded; the user's registry file is the fallback.
        var lastUse = ProfileRules.Latest(
            ProfileRules.FromFileTime(Dword(key, "LocalProfileLoadTimeHigh"), Dword(key, "LocalProfileLoadTimeLow")),
            ProfileRules.FromFileTime(Dword(key, "LocalProfileUnloadTimeHigh"), Dword(key, "LocalProfileUnloadTimeLow")));
        if (lastUse is null && exists)
        {
            var hive = System.IO.Path.Combine(path, "NTUSER.DAT");
            lastUse = File.Exists(hive) ? File.GetLastWriteTime(hive) : null;
        }

        var bare = sid.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) ? sid[..^4] : sid;
        return new UserProfile(
            sid,
            AccountName(bare),
            path,
            SizeBytes: null,
            SizeComplete: true,
            lastUse,
            IsSignedIn: !ProfileRules.IsLeftoverSid(sid) && IsLoaded(sid),
            IsCurrent: string.Equals(bare, currentSid, StringComparison.OrdinalIgnoreCase),
            FolderExists: exists);
    }

    // A signed-in user has the registry file of the profile loaded below HKEY_USERS.
    private static bool IsLoaded(string sid)
    {
        using var loaded = Registry.Users.OpenSubKey(sid, writable: false);
        return loaded is not null;
    }

    // The registry stores a 32-bit number; a value above 2^31 comes back as a negative int.
    private static uint Dword(RegistryKey key, string name) =>
        key.GetValue(name) is int value ? unchecked((uint)value) : 0;

    private static string AccountName(string sid)
    {
        try
        {
            return new SecurityIdentifier(sid).Translate(typeof(NTAccount)).Value;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return string.Empty;
        }
    }

    private static string? CurrentSid()
    {
        try
        {
            return WindowsIdentity.GetCurrent().User?.Value;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}
