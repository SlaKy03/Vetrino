using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32;
using Vetrino.Core.Startup.Windows;

namespace Vetrino.Core.Programs.Windows;

/// <summary>
/// Reads what still points into folders: the files of running programs, the programs of the installed services
/// and the commands of the startup items. Only reads; whatever cannot be read is left out.
/// </summary>
[SupportedOSPlatform("windows")]
public static class WindowsFolderUse
{
    private const uint QueryLimitedInformation = 0x1000;
    private const string ServicesKey = @"SYSTEM\CurrentControlSet\Services";

    public static FolderUse Read()
    {
        var paths = new List<string>();
        paths.AddRange(RunningPrograms());
        paths.AddRange(ServicePrograms());
        paths.AddRange(StartupCommands());
        return new FolderUse(paths);
    }

    private static List<string> RunningPrograms()
    {
        var paths = new List<string>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (ImagePath(process.Id) is { } path)
                {
                    paths.Add(path);
                }
            }
        }

        return paths;
    }

    // Limited information is enough to read the file name, also for most programs of other users and services.
    private static string? ImagePath(int processId)
    {
        var handle = OpenProcess(QueryLimitedInformation, false, (uint)processId);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var buffer = new StringBuilder(1024);
            var size = buffer.Capacity;
            return QueryFullProcessImageNameW(handle, 0, buffer, ref size) ? buffer.ToString(0, size) : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static List<string> ServicePrograms()
    {
        var paths = new List<string>();
        try
        {
            using var services = Registry.LocalMachine.OpenSubKey(ServicesKey);
            if (services is null)
            {
                return paths;
            }

            foreach (var name in services.GetSubKeyNames())
            {
                using var service = services.OpenSubKey(name);
                if (service?.GetValue("ImagePath") is string image && image.Trim().Length > 0)
                {
                    paths.Add(Environment.ExpandEnvironmentVariables(image));
                }
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            // What could be read is still used.
        }

        return paths;
    }

    private static IEnumerable<string> StartupCommands() =>
        new WindowsStartupStore().ReadAll().Entries.Select(e => Environment.ExpandEnvironmentVariables(e.Command));

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, StringBuilder name, ref int size);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
}
