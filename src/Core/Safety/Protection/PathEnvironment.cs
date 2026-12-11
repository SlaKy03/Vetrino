namespace Vetrino.Core.Safety.Protection;

/// <summary>
/// The folders that <see cref="ProtectedPaths"/> protects. Read from the running
/// system by <see cref="FromSystem"/>; tests build their own.
/// </summary>
public sealed record PathEnvironment
{
    /// <summary>The Windows folder, usually <c>C:\Windows</c>.</summary>
    public string? WindowsDirectory { get; init; }

    /// <summary>Program Files, Program Files (x86), their Common Files and ProgramData.</summary>
    public IReadOnlyList<string> ProgramDirectories { get; init; } = [];

    /// <summary>The folder that holds the user profiles, usually <c>C:\Users</c>.</summary>
    public string? UsersDirectory { get; init; }

    /// <summary>Every user profile folder, for example <c>C:\Users\Anna</c>.</summary>
    public IReadOnlyList<string> ProfileDirectories { get; init; } = [];

    /// <summary>Personal folders found outside the usual place, for example a redirected Documents.</summary>
    public IReadOnlyList<string> PersonalDirectories { get; init; } = [];

    /// <summary>Vetrino's own folders: where it runs from and where it keeps logs and backups.</summary>
    public IReadOnlyList<string> OwnDirectories { get; init; } = [];

    /// <summary>Reads the folders of the running system.</summary>
    public static PathEnvironment FromSystem(string dataDirectory)
    {
        static string Folder(Environment.SpecialFolder folder) =>
            Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

        var profile = Folder(Environment.SpecialFolder.UserProfile);

        // Run as SYSTEM (for example from a deployment tool) the profile is
        // Windows\System32\config\systemprofile, so its parent is not the folder
        // of the user profiles: the registry says where they really are.
        var registered = OperatingSystem.IsWindows() ? ProfileList.Read() : ProfileList.Empty;
        var users = registered.ProfilesDirectory
            ?? (string.IsNullOrEmpty(profile) ? null : Path.GetDirectoryName(profile));

        return new PathEnvironment
        {
            WindowsDirectory = Folder(Environment.SpecialFolder.Windows),
            ProgramDirectories =
            [
                Folder(Environment.SpecialFolder.ProgramFiles),
                Folder(Environment.SpecialFolder.ProgramFilesX86),
                Folder(Environment.SpecialFolder.CommonProgramFiles),
                Folder(Environment.SpecialFolder.CommonProgramFilesX86),
                Folder(Environment.SpecialFolder.CommonApplicationData),
            ],
            UsersDirectory = users,
            ProfileDirectories = [profile, .. registered.Profiles, .. ListFolders(users)],
            PersonalDirectories =
            [
                Folder(Environment.SpecialFolder.Desktop),
                Folder(Environment.SpecialFolder.MyDocuments),
                Folder(Environment.SpecialFolder.MyPictures),
                Folder(Environment.SpecialFolder.MyMusic),
                Folder(Environment.SpecialFolder.MyVideos),
                Folder(Environment.SpecialFolder.Favorites),
                Folder(Environment.SpecialFolder.CommonDesktopDirectory),
                Folder(Environment.SpecialFolder.CommonDocuments),
            ],
            OwnDirectories = [OwnLocation(AppContext.BaseDirectory, Environment.ProcessPath), dataDirectory],
        };
    }

    /// <summary>
    /// What to protect of the place Vetrino runs from: its folder, or only its own file when that folder is the
    /// root of a drive, because a protected folder covers everything inside it.
    /// </summary>
    internal static string OwnLocation(string baseDirectory, string? processPath)
    {
        var root = Path.GetPathRoot(baseDirectory);
        var isRoot = !string.IsNullOrEmpty(root)
            && string.Equals(
                baseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);
        return isRoot && !string.IsNullOrEmpty(processPath) ? processPath : baseDirectory;
    }

    private static IEnumerable<string> ListFolders(string? parent)
    {
        if (string.IsNullOrEmpty(parent))
        {
            return [];
        }

        try
        {
            return Directory.GetDirectories(parent);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
