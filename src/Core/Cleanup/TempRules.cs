namespace Vetrino.Core.Cleanup;

/// <summary>
/// Which entries of a Temp folder may be removed: only those older than <see cref="Age"/> that are not in use.
/// Shared by the temporary files repair and the Cleanup page, so both remove exactly the same things.
/// </summary>
internal static class TempRules
{
    /// <summary>Temporary files younger than this are left alone: a program may still use them.</summary>
    public static readonly TimeSpan Age = TimeSpan.FromDays(1);

    /// <summary>
    /// Folders of Temp that are never cleaned. <c>.net</c> is where .NET unpacks single-file programs,
    /// Vetrino included: removing it would break programs that are running.
    /// </summary>
    private static readonly string[] KeptNames = [".net"];

    private static readonly EnumerationOptions AllEntries = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = false,
        AttributesToSkip = 0,
    };

    /// <summary>The entries directly inside <paramref name="folder"/> that may be removed. Nothing when it does not exist.</summary>
    public static IEnumerable<FileSystemInfo> RemovableEntries(string folder, DateTime cutoffUtc)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            yield break;
        }

        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false };
        foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", options))
        {
            if (!KeptNames.Contains(entry.Name, StringComparer.OrdinalIgnoreCase) && IsOldAndUnused(entry, cutoffUtc))
            {
                yield return entry;
            }
        }
    }

    /// <summary>
    /// True when nothing in the entry was created or changed after the cutoff and no file in it is open.
    /// A folder is checked down to its last file, so a setup that is unpacking into an old folder keeps
    /// it; the creation time counts too, because unpacked or copied files keep their old change time.
    /// Anything that cannot be read is treated as in use.
    /// </summary>
    public static bool IsOldAndUnused(FileSystemInfo entry, DateTime cutoffUtc)
    {
        if (entry.CreationTimeUtc >= cutoffUtc || entry.LastWriteTimeUtc >= cutoffUtc)
        {
            return false;
        }

        if (entry is FileInfo file)
        {
            return !IsInUse(file);
        }

        // A link is removed as a link: what it points to is not deleted, so it is not checked.
        if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return true;
        }

        try
        {
            return ((DirectoryInfo)entry).EnumerateFileSystemInfos("*", AllEntries).All(child => IsOldAndUnused(child, cutoffUtc));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private static bool IsInUse(FileInfo file)
    {
        try
        {
            using var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }
}
