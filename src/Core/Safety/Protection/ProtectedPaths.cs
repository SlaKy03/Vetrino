using Vetrino.Core.Localization;

namespace Vetrino.Core.Safety.Protection;

/// <summary>
/// Decides whether a file or folder may be deleted. Two kinds of protection:
/// <list type="bullet">
/// <item><b>Protected folders</b> (Program Files, a user profile, AppData...):
/// the folder itself and every folder that contains it can never be deleted,
/// but what is inside may be, for example a program's leftovers.</item>
/// <item><b>Protected trees</b> (Windows, every user profile, personal folders,
/// Vetrino's own folders): nothing inside can be deleted, apart from the listed
/// exceptions of that tree, such as <c>Windows\Temp</c> or a profile's
/// <c>AppData\Local</c>.</item>
/// </list>
/// Drive roots, system folders such as <c>System Volume Information</c>, boot
/// and recovery items at the root of a drive and registry hive files are always
/// protected.
/// </summary>
public sealed class ProtectedPaths
{
    /// <summary>Personal folders of every profile: nothing inside them is deleted.</summary>
    internal static readonly string[] PersonalFolderNames =
    [
        "Desktop", "Documents", "Downloads", "Pictures", "Music", "Videos",
        "Favorites", "Contacts", "Links", "Saved Games", "Searches", "OneDrive",
        @"AppData\Local\Microsoft", @"AppData\Roaming\Microsoft", @"AppData\Local\Packages",
    ];

    /// <summary>Profile folders that are protected themselves but whose content may be cleaned.</summary>
    internal static readonly string[] ProfileFolderNames =
    [
        "AppData", @"AppData\Local", @"AppData\Roaming", @"AppData\LocalLow",
        @"AppData\Local\Temp", @"AppData\Local\Programs",
    ];

    /// <summary>
    /// The only parts of a profile where something may be deleted: program settings and caches.
    /// Everything else in a profile (its root, <c>.ssh</c>, project folders...) belongs to the user.
    /// </summary>
    internal static readonly string[] ProfileExceptionNames = [@"AppData\Local", @"AppData\Roaming", @"AppData\LocalLow"];

    /// <summary>Windows components inside Program Files and ProgramData: nothing inside them is deleted.</summary>
    internal static readonly string[] ProgramTreeNames =
    [
        "Microsoft", "WindowsApps", "ModifiableWindowsApps", "Windows Defender",
        "Windows Defender Advanced Threat Protection", "Windows NT", "Windows Mail",
        "Windows Media Player", "Windows Photo Viewer", "Windows Security", "WindowsPowerShell",
        "Internet Explorer", "Microsoft Update Health Tools", "Packages",

        // Shared runtimes and the installer files that repairing or removing a program needs later.
        "dotnet", "microsoft shared", "System", "Package Cache",
    ];

    /// <summary>Folders inside Windows whose content may be cleaned.</summary>
    internal static readonly string[] WindowsExceptionNames = ["Temp", "SoftwareDistribution"];

    /// <summary>Names that are protected wherever they appear.</summary>
    internal static readonly string[] SystemNames = ["System Volume Information", "$Recycle.Bin", "$WinREAgent"];

    /// <summary>
    /// Boot, recovery and paging items at the root of a drive: the item and
    /// everything inside it are protected, on any drive.
    /// </summary>
    internal static readonly string[] DriveRootNames =
    [
        "Boot", "EFI", "Recovery", "bootmgr", "BOOTNXT", "BOOTSECT.BAK", "pagefile.sys",
        "hiberfil.sys", "swapfile.sys", "Config.Msi", "Documents and Settings", "$SysReset",

        // An upgrade of Windows in progress, and the previous Windows kept for going back.
        "$Windows.~BT", "$Windows.~WS", "$WINDOWS.~LS", "Windows.old",
    ];

    /// <summary>
    /// Start of the names of registry hive files and their logs (<c>NTUSER.DAT</c>,
    /// <c>ntuser.dat.LOG1</c>, <c>UsrClass.dat</c>...), protected wherever they are,
    /// because a profile can live outside the usual folder.
    /// </summary>
    internal static readonly string[] HiveFilePrefixes = ["ntuser.", "UsrClass.dat"];

    private readonly List<string> _folders = [];
    private readonly List<string> _trees = [];
    private readonly List<(string Tree, string Exception)> _treeExceptions = [];
    private readonly List<string> _profiles = [];

    public ProtectedPaths(PathEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);

        if (PathRules.TryCanonical(environment.WindowsDirectory) is { } windows)
        {
            WindowsDirectory = windows;
            _trees.Add(windows);
            foreach (var name in WindowsExceptionNames)
            {
                _treeExceptions.Add((windows, Path.Combine(windows, name)));
                _folders.Add(Path.Combine(windows, name));
            }
        }

        AddAll(_folders, environment.ProgramDirectories);
        foreach (var program in _folders.ToList())
        {
            _trees.AddRange(ProgramTreeNames.Select(name => Path.Combine(program, name)));
        }

        AddAll(_folders, [environment.UsersDirectory]);
        AddAll(_profiles, environment.ProfileDirectories);
        AddAll(_trees, environment.PersonalDirectories);
        AddAll(_trees, environment.OwnDirectories);

        foreach (var profile in _profiles)
        {
            _trees.Add(profile);
            _treeExceptions.AddRange(ProfileExceptionNames.Select(name => (profile, Path.Combine(profile, name))));
            _folders.AddRange(ProfileFolderNames.Select(name => Path.Combine(profile, name)));
            _trees.AddRange(PersonalFolderNames.Select(name => Path.Combine(profile, name)));
        }

        // Deepest first, so the reason names the most precise folder (Documents rather than the profile).
        _trees.Sort((a, b) => b.Length.CompareTo(a.Length));
    }

    /// <summary>The Windows folder, in its full form; null when it is not known.</summary>
    internal string? WindowsDirectory { get; }

    /// <summary>Protection for the files and folders of the running system.</summary>
    public static ProtectedPaths ForSystem(string dataDirectory) =>
        new(PathEnvironment.FromSystem(dataDirectory));

    /// <summary>Checks a path. <paramref name="canonical"/> is set when the path is valid.</summary>
    public ProtectionVerdict Check(string? path, out string? canonical)
    {
        canonical = PathRules.Normalize(path, out var invalid);
        if (canonical is null)
        {
            return ProtectionVerdict.Blocked(invalid!);
        }

        return Check(canonical);
    }

    private ProtectionVerdict Check(string path)
    {
        if (PathRules.IsDriveRoot(path))
        {
            return Blocked(TextKeys.SafetyReasonProtected, path);
        }

        var segments = PathRules.Segments(path).ToList();
        if (segments.FirstOrDefault(s => SystemNames.Contains(s, StringComparer.OrdinalIgnoreCase)) is { } system)
        {
            return Blocked(TextKeys.SafetyReasonInsideProtected, system);
        }

        if (DriveRootNames.Contains(segments[0], StringComparer.OrdinalIgnoreCase))
        {
            var rootItem = Path.Combine(path[..3], segments[0]);
            return segments.Count == 1
                ? Blocked(TextKeys.SafetyReasonProtected, rootItem)
                : Blocked(TextKeys.SafetyReasonInsideProtected, rootItem);
        }

        if (HiveFilePrefixes.Any(prefix => segments[^1].StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            return Blocked(TextKeys.SafetyReasonProtected, path);
        }

        foreach (var protectedPath in _folders.Concat(_trees))
        {
            if (string.Equals(path, protectedPath, StringComparison.OrdinalIgnoreCase))
            {
                return Blocked(TextKeys.SafetyReasonProtected, protectedPath);
            }

            if (PathRules.IsInside(protectedPath, path))
            {
                return Blocked(TextKeys.SafetyReasonContainsProtected, protectedPath);
            }
        }

        // An exception opens only its own tree: AppData\Local of a profile does not open the
        // personal folders inside it, such as AppData\Local\Microsoft.
        foreach (var tree in _trees)
        {
            if (PathRules.IsInside(path, tree)
                && !_treeExceptions.Any(e => string.Equals(e.Tree, tree, StringComparison.OrdinalIgnoreCase) && PathRules.IsInside(path, e.Exception)))
            {
                return Blocked(TextKeys.SafetyReasonInsideProtected, tree);
            }
        }

        return ProtectionVerdict.Allowed;
    }

    private static ProtectionVerdict Blocked(string key, string path) =>
        ProtectionVerdict.Blocked(Text.Format(key, path));

    private static void AddAll(List<string> target, IEnumerable<string?> paths)
    {
        foreach (var path in paths)
        {
            // A drive root is always protected by itself. As a tree it would protect the whole drive: with
            // Vetrino started from the root of a USB stick or of C:, nothing on that drive could be cleaned.
            if (PathRules.TryCanonical(path) is { } canonical
                && !PathRules.IsDriveRoot(canonical)
                && !target.Contains(canonical, StringComparer.OrdinalIgnoreCase))
            {
                target.Add(canonical);
            }
        }
    }
}
