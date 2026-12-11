using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Profiles.Windows;

/// <summary>
/// The entries below the ProfileList key. Only names that are an account identifier (<c>S-1-...</c>, optionally
/// with <c>.bak</c>) are ever opened, renamed or deleted, whatever the caller passes.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed partial class WindowsProfileKeyStore(ProfileRegistryLayout layout, IRegistryStore registry) : IProfileKeyStore
{
    [GeneratedRegex(@"^S-1-[0-9]+(-[0-9]+)*(\.bak)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ValidName();

    public IReadOnlyList<ProfileKey> ReadKeys()
    {
        using var list = OpenList(writable: false);
        var keys = new List<ProfileKey>();
        if (list is null)
        {
            return keys;
        }

        foreach (var name in list.GetSubKeyNames().Where(n => ValidName().IsMatch(n)))
        {
            using var key = list.OpenSubKey(name, writable: false);
            if (key is not null)
            {
                keys.Add(new ProfileKey(name, (key.GetValue("ProfileImagePath") as string ?? string.Empty).Trim(), key.GetValue("State") is int state ? state : null));
            }
        }

        return keys;
    }

    public void Export(string name, string regFile)
    {
        Check(name);
        var hive = layout.MachineTestRoot.Length > 0 ? "HKCU" : "HKLM";
        var prefix = layout.MachineTestRoot.Length > 0 ? layout.MachineTestRoot + @"\" : string.Empty;
        var path = RegistryKeyPath.TryParse($@"{hive}\{prefix}{layout.ProfileListKey}\{name}")
            ?? throw new ArgumentException(name, nameof(name));
        registry.Export(path, regFile);
    }

    public void Delete(string name)
    {
        Check(name);
        using var list = OpenList(writable: true) ?? throw new InvalidOperationException(layout.ProfileListKey);
        list.DeleteSubKeyTree(name, throwOnMissingSubKey: false);
    }

    public void Rename(string name, string newName)
    {
        Check(name);
        Check(newName);
        using var list = OpenList(writable: true) ?? throw new InvalidOperationException(layout.ProfileListKey);
        if (list.OpenSubKey(newName) is { } existing)
        {
            existing.Dispose();
            throw new IOException(newName);
        }

        using var source = list.OpenSubKey(name, writable: false) ?? throw new IOException(name);
        try
        {
            using var target = list.CreateSubKey(newName);
            Copy(source, target);
        }
        catch
        {
            // A half-copied entry would look like a profile: it is removed, and the original stays as it was.
            list.DeleteSubKeyTree(newName, throwOnMissingSubKey: false);
            throw;
        }

        list.DeleteSubKeyTree(name, throwOnMissingSubKey: false);
    }

    public void ResetState(string name)
    {
        Check(name);
        using var list = OpenList(writable: false) ?? throw new InvalidOperationException(layout.ProfileListKey);
        using var key = list.OpenSubKey(name, writable: true) ?? throw new IOException(name);
        key.SetValue("State", 0, RegistryValueKind.DWord);
        key.SetValue("RefCount", 0, RegistryValueKind.DWord);
    }

    private static void Check(string name)
    {
        if (!ValidName().IsMatch(name))
        {
            throw new ArgumentException(name, nameof(name));
        }
    }

    private static void Copy(RegistryKey from, RegistryKey to)
    {
        foreach (var value in from.GetValueNames())
        {
            to.SetValue(value, from.GetValue(value, null, RegistryValueOptions.DoNotExpandEnvironmentNames)!, from.GetValueKind(value));
        }

        foreach (var child in from.GetSubKeyNames())
        {
            using var source = from.OpenSubKey(child, writable: false);
            using var target = to.CreateSubKey(child);
            if (source is not null)
            {
                Copy(source, target);
            }
        }
    }

    // The key is opened in the 64-bit view, where Windows keeps the real list.
    private RegistryKey? OpenList(bool writable)
    {
        if (layout.MachineTestRoot.Length > 0)
        {
            return Registry.CurrentUser.OpenSubKey($@"{layout.MachineTestRoot}\{layout.ProfileListKey}", writable);
        }

        using var machine = RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, RegistryView.Registry64);
        return machine.OpenSubKey(layout.ProfileListKey, writable);
    }
}
