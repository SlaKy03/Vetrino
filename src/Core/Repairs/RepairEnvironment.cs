using System.Security.Principal;

namespace Vetrino.Core.Repairs;

/// <summary>
/// What the repairs need to know about the machine they run on. Read from the
/// running system by <see cref="FromSystem"/>; tests build their own.
/// </summary>
public sealed record RepairEnvironment
{
    public bool IsWindows { get; init; }

    /// <summary>True only for a process running elevated (a member of Administrators that has not been through UAC does not count).</summary>
    public bool IsAdministrator { get; init; }

    /// <summary>Folder of the Windows tools, usually <c>C:\Windows\System32</c>.</summary>
    public string SystemDirectory { get; init; } = string.Empty;

    /// <summary>The Windows folder, usually <c>C:\Windows</c>.</summary>
    public string WindowsDirectory { get; init; } = string.Empty;

    /// <summary>Temp folder of the current user.</summary>
    public string UserTempDirectory { get; init; } = string.Empty;

    /// <summary>The shared <c>Windows\Temp</c> folder.</summary>
    public string WindowsTempDirectory { get; init; } = string.Empty;

    /// <summary>Where Windows Update keeps the files it has downloaded: <c>Windows\SoftwareDistribution\Download</c>.</summary>
    public string UpdateDownloadDirectory =>
        string.IsNullOrEmpty(WindowsDirectory) ? string.Empty : Path.Combine(WindowsDirectory, "SoftwareDistribution", "Download");

    /// <summary>
    /// True when Windows Update waits for a restart to finish installing. Its downloads are left alone until then.
    /// </summary>
    public bool UpdateRestartPending { get; init; }

    /// <summary>The Windows Update folders that may be renamed, and nothing else.</summary>
    public IEnumerable<string> RenamableFolders =>
    [
        Path.Combine(WindowsDirectory, "SoftwareDistribution"),
        Path.Combine(SystemDirectory, "catroot2"),
    ];

    /// <summary>
    /// File Explorer by its full path. A program started by name alone is looked for next to Vetrino first, so a
    /// file with the same name in the Downloads folder or on a USB stick would be started in its place.
    /// </summary>
    public string ExplorerPath => InFolder(WindowsDirectory, "explorer.exe");

    /// <summary>A tool of Windows by its full path in the system folder, for the same reason as <see cref="ExplorerPath"/>.</summary>
    public string SystemToolPath(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (fileName.IndexOfAny(['\\', '/', ':']) >= 0)
        {
            throw new ArgumentException("A file name without a folder is expected.", nameof(fileName));
        }

        return InFolder(SystemDirectory, fileName);
    }

    private static string InFolder(string folder, string fileName) =>
        Path.IsPathFullyQualified(folder)
            ? Path.Combine(folder, fileName)
            : throw new InvalidOperationException("The Windows folder is not known.");

    public static RepairEnvironment FromSystem()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows, Environment.SpecialFolderOption.DoNotVerify);
        return new RepairEnvironment
        {
            IsWindows = OperatingSystem.IsWindows(),
            IsAdministrator = IsElevated(),
            SystemDirectory = Environment.SystemDirectory,
            WindowsDirectory = windows,
            UserTempDirectory = Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            WindowsTempDirectory = string.IsNullOrEmpty(windows) ? string.Empty : Path.Combine(windows, "Temp"),
            UpdateRestartPending = IsUpdateRestartPending(),
        };
    }

    // Windows Update creates this key when installed updates need a restart and removes it after the restart.
    private const string RebootRequiredKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired";

    private static bool IsUpdateRestartPending()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(RebootRequiredKey);
            return key is not null;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            // Cannot tell: be careful and treat it as pending.
            return true;
        }
    }

    private static bool IsElevated()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
