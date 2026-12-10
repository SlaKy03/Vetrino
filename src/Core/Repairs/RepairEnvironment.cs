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

    /// <summary>The Windows Update folders that may be renamed, and nothing else.</summary>
    public IEnumerable<string> RenamableFolders =>
    [
        Path.Combine(WindowsDirectory, "SoftwareDistribution"),
        Path.Combine(SystemDirectory, "catroot2"),
    ];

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
        };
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
