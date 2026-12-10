namespace Vetrino.Core.Programs;

/// <summary>
/// Which entries of the Uninstall keys are programs the user would recognise, which ones Vetrino never
/// removes and which ones deserve a warning. Pure, so it is tested directly.
/// </summary>
public static class ProgramRules
{
    /// <summary>Kinds of entries that are updates of another program, not programs: Windows hides them too.</summary>
    private static readonly string[] UpdateReleaseTypes = ["Update", "Hotfix", "Security Update", "Update Rollup", "Service Pack"];

    /// <summary>
    /// Parts of Windows or things other programs need to work: the Edge browser and its WebView2 runtime,
    /// the update health tools and driver packages. Listed, never removed by Vetrino.
    /// </summary>
    private static readonly string[] ProtectedPrefixes =
    [
        "Microsoft Edge",
        "Microsoft Update Health Tools",
        "Windows Driver Package",
    ];

    /// <summary>Runtimes shared by other programs: they can be removed, with a warning.</summary>
    private static readonly string[] SharedRuntimePrefixes =
    [
        "Microsoft Visual C++",
        "Microsoft .NET",
        "Microsoft ASP.NET Core",
        "Microsoft Windows Desktop Runtime",
        "Java ",
        "Microsoft DirectX",
    ];

    /// <summary>
    /// True for an entry "Installed apps" would show: it has a name and a way to be removed, and it is not
    /// a hidden system component or an update of another program.
    /// </summary>
    public static bool IsListed(string? displayName, bool hasUninstaller, bool systemComponent, string? parentKeyName, string? releaseType) =>
        !string.IsNullOrWhiteSpace(displayName)
        && hasUninstaller
        && !systemComponent
        && string.IsNullOrWhiteSpace(parentKeyName)
        && !UpdateReleaseTypes.Contains(releaseType?.Trim(), StringComparer.OrdinalIgnoreCase);

    public static bool IsProtected(InstalledProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return ProtectedPrefixes.Any(p => program.Name.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A runtime other programs may need (Visual C++, .NET, Java...).</summary>
    public static bool IsSharedRuntime(InstalledProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return SharedRuntimePrefixes.Any(p => program.Name.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>InstallDate as Windows writes it (<c>yyyyMMdd</c>), or null when it is missing or not a date.</summary>
    public static DateOnly? ParseInstallDate(string? value) =>
        DateOnly.TryParseExact(value?.Trim(), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date)
            ? date
            : null;
}
