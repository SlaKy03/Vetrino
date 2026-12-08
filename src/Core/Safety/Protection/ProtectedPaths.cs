using Vetrino.Core.Localization;

namespace Vetrino.Core.Safety.Protection;

/// <summary>
/// Decides whether a file or folder may be deleted. Two kinds of protection:
/// <list type="bullet">
/// <item><b>Protected folders</b> (Program Files, a user profile, AppData...):
/// the folder itself and every folder that contains it can never be deleted,
/// but what is inside may be, for example a program's leftovers.</item>
/// <item><b>Protected trees</b> (Windows, personal folders, Vetrino's own
/// folders): nothing inside can be deleted, apart from listed exceptions such as
/// <c>Windows\Temp</c>.</item>
/// </list>
/// Drive roots and system folders such as <c>System Volume Information</c> are
/// always protected.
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

    /// <summary>Windows components inside Program Files and ProgramData: nothing inside them is deleted.</summary>
    internal static readonly string[] ProgramTreeNames =
    [
        "Microsoft", "WindowsApps", "ModifiableWindowsApps", "Windows Defender",
        "Windows Defender Advanced Threat Protection", "Windows NT", "Windows Mail",
        "Windows Media Player", "Windows Photo Viewer", "Windows Security", "WindowsPowerShell",
        "Internet Explorer", "Microsoft Update Health Tools", "Packages",
    ];

    /// <summary>Folders inside Windows whose content may be cleaned.</summary>
    internal static readonly string[] WindowsExceptionNames = ["Temp", "SoftwareDistribution"];

    /// <summary>Names that are protected wherever they appear.</summary>
    internal static readonly string[] SystemNames = ["System Volume Information", "$Recycle.Bin", "$WinREAgent"];

    private readonly List<string> _folders = [];
    private readonly List<string> _trees = [];
    private readonly List<string> _treeExceptions = [];
    private readonly List<string> _profiles = [];

    public ProtectedPaths(PathEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);

        if (PathRules.TryCanonical(environment.WindowsDirectory) is { } windows)
        {
            _trees.Add(windows);
            foreach (var name in WindowsExceptionNames)
            {
                _treeExceptions.Add(Path.Combine(windows, name));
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
            _folders.Add(profile);
            _folders.AddRange(ProfileFolderNames.Select(name => Path.Combine(profile, name)));
            _trees.AddRange(PersonalFolderNames.Select(name => Path.Combine(profile, name)));
        }
    }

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

        if (PathRules.Segments(path).FirstOrDefault(s => SystemNames.Contains(s, StringComparer.OrdinalIgnoreCase)) is { } system)
        {
            return Blocked(TextKeys.SafetyReasonInsideProtected, system);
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

        foreach (var tree in _trees)
        {
            if (PathRules.IsInside(path, tree) && !_treeExceptions.Any(e => PathRules.IsInside(path, e)))
            {
                return Blocked(TextKeys.SafetyReasonInsideProtected, tree);
            }
        }

        // Personal folders with a suffix, such as "OneDrive - Contoso".
        foreach (var profile in _profiles)
        {
            if (PathRules.IsInside(path, profile)
                && path[(profile.Length + 1)..].StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase))
            {
                return Blocked(TextKeys.SafetyReasonInsideProtected, Path.Combine(profile, "OneDrive"));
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
            if (PathRules.TryCanonical(path) is { } canonical
                && !target.Contains(canonical, StringComparer.OrdinalIgnoreCase))
            {
                target.Add(canonical);
            }
        }
    }
}
