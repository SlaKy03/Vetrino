using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Vetrino.Core.Overview.Windows;

/// <summary>
/// Tells whether Windows is waiting for a restart to finish an update, an installation or a file replacement.
/// It looks at the three places Windows itself uses for this and only reads them.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class RestartPendingReader
{
    private const string ServicingKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending";
    private const string UpdateKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired";
    private const string SessionKey = @"SYSTEM\CurrentControlSet\Control\Session Manager";

    public static bool Read()
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        if (Exists(machine, ServicingKey) || Exists(machine, UpdateKey))
        {
            return true;
        }

        using var session = machine.OpenSubKey(SessionKey);
        return session?.GetValue("PendingFileRenameOperations") is string[] { Length: > 0 };
    }

    private static bool Exists(RegistryKey machine, string path)
    {
        using var key = machine.OpenSubKey(path);
        return key is not null;
    }
}
