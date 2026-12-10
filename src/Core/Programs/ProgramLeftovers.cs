namespace Vetrino.Core.Programs;

/// <summary>The folders where programs are installed. Only a folder inside one of them can be a leftover.</summary>
public sealed record LeftoverRoots(IReadOnlyList<string> Folders)
{
    public static LeftoverRoots None { get; } = new([]);

    /// <summary>Program Files, Program Files (x86) and the per-user <c>AppData\Local\Programs</c>.</summary>
    public static LeftoverRoots FromSystem()
    {
        static string Folder(Environment.SpecialFolder folder) =>
            Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

        var local = Folder(Environment.SpecialFolder.LocalApplicationData);
        return new LeftoverRoots(
        [
            Folder(Environment.SpecialFolder.ProgramFiles),
            Folder(Environment.SpecialFolder.ProgramFilesX86),
            local.Length == 0 ? string.Empty : Path.Combine(local, "Programs"),
        ]);
    }
}

/// <summary>
/// Finds what a removed program left behind: only its own install folder, and only when it is a program
/// folder (one or two levels below Program Files or <c>AppData\Local\Programs</c>) that no other installed
/// program uses. Pure, so it is tested directly. Nothing here deletes: the folders go through the safe
/// deleter, with a backup, after confirmation.
/// </summary>
public static class ProgramLeftovers
{
    private const int MaxDepth = 2;

    /// <param name="removed">The program that was uninstalled.</param>
    /// <param name="remaining">The programs still installed after it.</param>
    /// <param name="roots">Where programs are installed.</param>
    /// <param name="exists">Tells whether a folder is still on disk.</param>
    public static IReadOnlyList<string> Find(
        InstalledProgram removed,
        IEnumerable<InstalledProgram> remaining,
        LeftoverRoots roots,
        Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(removed);
        ArgumentNullException.ThrowIfNull(remaining);
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(exists);

        if (Normalize(removed.InstallLocation) is not { } folder || !IsProgramFolder(folder, roots) || !exists(folder))
        {
            return [];
        }

        // Another program that lives in the folder, or around it, still needs it.
        foreach (var other in remaining)
        {
            if (other.Id.Equals(removed.Id, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var used in Locations(other))
            {
                if (Overlaps(folder, used))
                {
                    return [];
                }
            }
        }

        return [folder];
    }

    private static IEnumerable<string> Locations(InstalledProgram program)
    {
        if (Normalize(program.InstallLocation) is { } location)
        {
            yield return location;
        }

        if (program.Uninstaller is { } command && !command.IsWindowsInstaller && Normalize(command.Program) is { } uninstaller)
        {
            yield return uninstaller;
        }
    }

    // Full path without a trailing separator, or null when the text is not a usable path.
    private static string? Normalize(string? value)
    {
        var text = value?.Trim().Trim('"').Trim();
        if (string.IsNullOrEmpty(text) || !Path.IsPathFullyQualified(text) || text.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(text));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private static bool IsProgramFolder(string folder, LeftoverRoots roots)
    {
        foreach (var rootText in roots.Folders)
        {
            if (Normalize(rootText) is not { } root || folder.Equals(root, StringComparison.OrdinalIgnoreCase) || !IsInside(folder, root))
            {
                continue;
            }

            var depth = Path.GetRelativePath(root, folder).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length;
            if (depth is >= 1 and <= MaxDepth)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Overlaps(string folder, string other) => IsInside(other, folder) || IsInside(folder, other);

    // True when path is the folder itself or below it.
    private static bool IsInside(string path, string folder) =>
        path.Equals(folder, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
