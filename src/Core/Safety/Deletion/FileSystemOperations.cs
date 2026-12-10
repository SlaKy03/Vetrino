using System.IO.Compression;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>A file, folder or link saved in a backup, with the size and time it had when it was saved.</summary>
internal sealed record BackedUpItem(FileSystemInfo Item, bool IsLink, long Length, DateTime LastWriteUtc);

/// <summary>
/// The low-level file work of safe deletion: zip backup and removal.
/// Links (symbolic links and junctions) are never followed: a link is backed up
/// and removed as a link, and what it points to is never touched.
/// Only <see cref="DeletePathChange"/> calls this, after the safety checks.
/// </summary>
internal static class FileSystemOperations
{
    private static readonly EnumerationOptions AllEntries = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = false,
        AttributesToSkip = 0,
    };

    public static bool IsLink(FileSystemInfo info) => info.Attributes.HasFlag(FileAttributes.ReparsePoint);

    /// <summary>
    /// Copies a file or a whole folder into a new zip and returns what was saved, each folder before its content.
    /// Fails, without deleting anything, if any file cannot be read; the incomplete zip is then removed so it
    /// can never be mistaken for a backup.
    /// </summary>
    public static IReadOnlyList<BackedUpItem> Backup(FileSystemInfo item, string zipPath)
    {
        var saved = new List<BackedUpItem>();
        try
        {
            using var stream = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None);
            using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
            Add(zip, item, item.Name, saved);
        }
        catch
        {
            TryDeleteIncompleteBackup(zipPath);
            throw;
        }

        return saved;
    }

    /// <summary>
    /// Deletes what <see cref="Backup"/> saved and nothing else, the content of a folder before the folder.
    /// A file that changed after it was saved, or a folder that holds something new, stops the deletion:
    /// what is not in the backup is never deleted.
    /// </summary>
    public static void Delete(IReadOnlyList<BackedUpItem> saved)
    {
        for (var i = saved.Count - 1; i >= 0; i--)
        {
            var (item, isLink, length, lastWriteUtc) = saved[i];
            item.Refresh();
            if (!item.Exists)
            {
                continue;
            }

            if (!isLink && item is FileInfo file && (file.Length != length || file.LastWriteTimeUtc != lastWriteUtc))
            {
                throw new IOException(Text.Format(TextKeys.SafetyReasonChangedSinceBackup, file.FullName));
            }

            if (!isLink && item is DirectoryInfo folder && folder.EnumerateFileSystemInfos("*", AllEntries).Any())
            {
                throw new IOException(Text.Format(TextKeys.SafetyReasonChangedSinceBackup, folder.FullName));
            }

            // For a junction or a folder link this removes only the link.
            ClearReadOnly(item);
            item.Delete();
        }
    }

    /// <summary>
    /// Deletes a file or folder that needs no backup (a cache that Windows fills again, an old backup of Vetrino),
    /// the content of a folder before the folder. Links are removed as links: what they point to is never touched.
    /// Returns the bytes freed.
    /// </summary>
    public static long DeleteWithoutBackup(FileSystemInfo item)
    {
        var items = new List<FileSystemInfo>();
        var bytes = Collect(item, items);
        for (var i = items.Count - 1; i >= 0; i--)
        {
            ClearReadOnly(items[i]);
            items[i].Delete();
        }

        return bytes;
    }

    private static long Collect(FileSystemInfo info, List<FileSystemInfo> items)
    {
        items.Add(info);
        if (IsLink(info))
        {
            return 0;
        }

        if (info is DirectoryInfo folder)
        {
            return folder.EnumerateFileSystemInfos("*", AllEntries).Sum(child => Collect(child, items));
        }

        return ((FileInfo)info).Length;
    }

    private static void Add(ZipArchive zip, FileSystemInfo info, string entryPath, List<BackedUpItem> saved)
    {
        if (IsLink(info))
        {
            AddLinkNote(zip, info, entryPath);
            saved.Add(new BackedUpItem(info, IsLink: true, 0, default));
        }
        else if (info is DirectoryInfo folder)
        {
            zip.CreateEntry(entryPath + "/");
            saved.Add(new BackedUpItem(folder, IsLink: false, 0, default));
            foreach (var child in folder.EnumerateFileSystemInfos("*", AllEntries))
            {
                Add(zip, child, $"{entryPath}/{child.Name}", saved);
            }
        }
        else
        {
            // Size and time are read from the file itself just before the copy: the values of a folder
            // listing can lag behind on NTFS.
            var file = (FileInfo)info;
            file.Refresh();
            var length = file.Length;
            var lastWriteUtc = file.LastWriteTimeUtc;
            zip.CreateEntryFromFile(file.FullName, entryPath, CompressionLevel.Fastest);
            saved.Add(new BackedUpItem(file, IsLink: false, length, lastWriteUtc));
        }
    }

    // A link is recorded as a small text entry: its content belongs to its target.
    private static void AddLinkNote(ZipArchive zip, FileSystemInfo link, string entryPath)
    {
        var entry = zip.CreateEntry(entryPath + ".link.txt");
        using var writer = new StreamWriter(entry.Open());
        writer.WriteLine($"Link: {link.FullName}");
        writer.WriteLine($"Target: {link.LinkTarget ?? "(unknown)"}");
    }

    private static void TryDeleteIncompleteBackup(string zipPath)
    {
        try
        {
            File.Delete(zipPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The original is untouched either way; a leftover empty or partial zip is only clutter.
        }
    }

    private static void ClearReadOnly(FileSystemInfo item)
    {
        // Never change attributes through a link: they could land on its target.
        if (!IsLink(item) && item.Attributes.HasFlag(FileAttributes.ReadOnly))
        {
            item.Attributes &= ~FileAttributes.ReadOnly;
        }
    }
}
