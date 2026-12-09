using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Vetrino.Core.Overview.Windows;

/// <summary>Lists what starts with Windows: Run keys and startup folders. It never changes them.</summary>
[SupportedOSPlatform("windows")]
internal static class StartupReader
{
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string RunKey32 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedRunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    /// <summary>Task Manager keeps the flags of the 32-bit Run key (WOW6432Node) apart, in Run32.</summary>
    private const string ApprovedRunKey32 = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32";
    private const string ApprovedFolderKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

    public static IReadOnlyList<StartupItem> Read()
    {
        var items = new List<StartupItem>();
        ReadRunKey(items, Registry.LocalMachine, "HKLM", RunKey, ApprovedRunKey, StartupScope.Machine);
        ReadRunKey(items, Registry.LocalMachine, "HKLM", RunKey32, ApprovedRunKey32, StartupScope.Machine);
        ReadRunKey(items, Registry.CurrentUser, "HKCU", RunKey, ApprovedRunKey, StartupScope.User);
        ReadFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), Registry.LocalMachine, StartupScope.Machine);
        ReadFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.Startup), Registry.CurrentUser, StartupScope.User);
        return items;
    }

    private static void ReadRunKey(List<StartupItem> items, RegistryKey hive, string hiveName, string path, string approvedPath, StartupScope scope)
    {
        using var key = hive.OpenSubKey(path);
        if (key is null)
        {
            return;
        }

        using var approved = hive.OpenSubKey(approvedPath);
        foreach (var name in key.GetValueNames())
        {
            var command = Convert.ToString(key.GetValue(name), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            var enabled = StartupApproval.IsEnabled(approved?.GetValue(name) as byte[]);
            items.Add(new StartupItem(string.IsNullOrEmpty(name) ? "(default)" : name, command, $@"{hiveName}\{path}", scope, enabled));
        }
    }

    private static void ReadFolder(List<StartupItem> items, string folder, RegistryKey hive, StartupScope scope)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            return;
        }

        using var approved = hive.OpenSubKey(ApprovedFolderKey);
        foreach (var file in Directory.EnumerateFiles(folder))
        {
            var name = Path.GetFileName(file);
            if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            items.Add(new StartupItem(Path.GetFileNameWithoutExtension(name), file, folder, scope, StartupApproval.IsEnabled(approved?.GetValue(name) as byte[])));
        }
    }
}
