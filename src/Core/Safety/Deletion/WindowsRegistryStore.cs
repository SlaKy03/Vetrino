using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using Vetrino.Core.Safety.Protection;
using Hive = Vetrino.Core.Safety.Protection.RegistryHive;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>
/// The real registry, 64-bit view. Backups are made with reg.exe so they are
/// standard .reg files that can be restored with a double click.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsRegistryStore : IRegistryStore
{
    private static readonly TimeSpan ExportTimeout = TimeSpan.FromMinutes(2);

    public bool KeyExists(RegistryKeyPath key)
    {
        ArgumentNullException.ThrowIfNull(key);
        using var root = OpenRoot(key.Hive);
        using var subKey = root.OpenSubKey(key.SubKey, writable: false);
        return subKey is not null;
    }

    public void Export(RegistryKeyPath key, string regFile)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(regFile);

        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "reg.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[] { "export", key.ToString(), regFile, "/y", "/reg:64" })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("reg.exe did not start.");
        // Both outputs are read in the background: a synchronous read would wait for the end of the program and the
        // limit below would never be reached.
        var errorTask = process.StandardError.ReadToEndAsync();
        var outputTask = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(ExportTimeout))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"reg.exe export of {key} did not finish.");
        }

        _ = outputTask.GetAwaiter().GetResult();

        var error = errorTask.GetAwaiter().GetResult().Trim();
        if (process.ExitCode != 0 || !File.Exists(regFile) || new FileInfo(regFile).Length == 0)
        {
            throw new IOException($"Backup of {key} failed (reg.exe exit code {process.ExitCode}). {error}".Trim());
        }
    }

    public void DeleteTree(RegistryKeyPath key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Segments.Count == 0)
        {
            throw new InvalidOperationException("A hive root cannot be deleted.");
        }

        using var root = OpenRoot(key.Hive);
        root.DeleteSubKeyTree(key.SubKey, throwOnMissingSubKey: true);
    }

    private static RegistryKey OpenRoot(Hive hive) => RegistryKey.OpenBaseKey(
        hive switch
        {
            Hive.LocalMachine => Microsoft.Win32.RegistryHive.LocalMachine,
            Hive.CurrentUser => Microsoft.Win32.RegistryHive.CurrentUser,
            Hive.Users => Microsoft.Win32.RegistryHive.Users,
            Hive.ClassesRoot => Microsoft.Win32.RegistryHive.ClassesRoot,
            Hive.CurrentConfig => Microsoft.Win32.RegistryHive.CurrentConfig,
            _ => throw new ArgumentOutOfRangeException(nameof(hive), hive, null),
        },
        RegistryView.Registry64);
}
