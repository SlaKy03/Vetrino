using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Vetrino.Core.Safety.Protection;

/// <summary>
/// The user profiles that Windows knows about, from
/// <c>HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList</c>.
/// </summary>
internal sealed record ProfileList(string? ProfilesDirectory, IReadOnlyList<string> Profiles)
{
    internal const string KeyPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";

    public static readonly ProfileList Empty = new(null, []);

    /// <summary>Reads the list; anything that cannot be read is left out.</summary>
    [SupportedOSPlatform("windows")]
    public static ProfileList Read()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(KeyPath);
            if (key is null)
            {
                return Empty;
            }

            var profiles = new List<string>();
            foreach (var name in key.GetSubKeyNames())
            {
                try
                {
                    using var entry = key.OpenSubKey(name);
                    if (entry?.GetValue("ProfileImagePath") is string path && !string.IsNullOrWhiteSpace(path))
                    {
                        profiles.Add(path);
                    }
                }
                catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
                {
                    // One unreadable profile does not hide the others.
                }
            }

            var directory = key.GetValue("ProfilesDirectory") as string;
            return new ProfileList(string.IsNullOrWhiteSpace(directory) ? null : directory, profiles);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return Empty;
        }
    }
}
