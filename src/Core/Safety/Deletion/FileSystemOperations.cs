using System.IO.Compression;
using System.Runtime.Versioning;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety.Protection;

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
        if (OperatingSystem.IsWindows())
        {
            DeleteThroughHandles(saved);
            return;
        }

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

    // Windows: each item is opened without following a link, checked to be the very item that was saved, at the
    // place where it was saved, and deleted through that handle. A folder on the path swapped for a link after the
    // checks (possible in a folder every user can write to, such as Windows\Temp) is then found and nothing
    // outside is deleted, even with administrator rights.
    [SupportedOSPlatform("windows")]
    private static void DeleteThroughHandles(IReadOnlyList<BackedUpItem> saved)
    {
        if (saved.Count == 0)
        {
            return;
        }

        var rootPath = saved[0].Item.FullName;
        using var root = WindowsItemHandle.Open(rootPath);
        if (root is null)
        {
            return;
        }

        var realRoot = root.FinalPath();
        if (!SamePath(realRoot, rootPath) && !SamePath(realRoot, PathRules.ExpandShortNames(rootPath)))
        {
            throw new IOException(Text.Format(TextKeys.SafetyReasonMovedSinceBackup, rootPath));
        }

        for (var i = saved.Count - 1; i >= 1; i--)
        {
            var path = saved[i].Item.FullName;
            using var handle = WindowsItemHandle.Open(path);
            if (handle is not null)
            {
                DeleteChecked(handle, saved[i], string.Concat(realRoot.TrimEnd('\\'), path.AsSpan(rootPath.TrimEnd('\\').Length)));
            }
        }

        DeleteChecked(root, saved[0], realRoot);
    }

    [SupportedOSPlatform("windows")]
    private static void DeleteChecked(WindowsItemHandle handle, BackedUpItem saved, string expectedPath)
    {
        var (item, isLink, length, lastWriteUtc) = saved;
        if (!SamePath(handle.FinalPath(), expectedPath))
        {
            throw new IOException(Text.Format(TextKeys.SafetyReasonMovedSinceBackup, item.FullName));
        }

        var isFolder = handle.Attributes.HasFlag(FileAttributes.Directory);
        var changed = handle.IsLink != isLink
            || isFolder != item is DirectoryInfo
            || (!isLink && !isFolder && (handle.Length != length || handle.LastWriteUtc != lastWriteUtc));
        if (changed)
        {
            throw new IOException(Text.Format(TextKeys.SafetyReasonChangedSinceBackup, item.FullName));
        }

        // For a junction or a folder link this removes only the link. Windows refuses a folder that holds
        // something added after the backup.
        handle.ClearReadOnly();
        handle.MarkForDeletion(() => Text.Format(TextKeys.SafetyReasonChangedSinceBackup, item.FullName));
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Deletes a file or folder that needs no backup (a cache that Windows fills again, an old backup of Vetrino),
    /// the content of a folder before the folder. Links are removed as links: what they point to is never touched.
    /// Returns the bytes freed.
    /// </summary>
    public static long DeleteWithoutBackup(FileSystemInfo item)
    {
        // The same deletion as after a backup, so the same checks apply on the way: on Windows each item is
        // deleted through a handle checked to be where it was listed, and what changed after it was listed stays.
        var items = new List<BackedUpItem>();
        var bytes = Collect(item, items);
        Delete(items);
        return bytes;
    }

    private static long Collect(FileSystemInfo info, List<BackedUpItem> items)
    {
        if (IsLink(info))
        {
            items.Add(new BackedUpItem(info, IsLink: true, 0, default));
            return 0;
        }

        if (info is DirectoryInfo folder)
        {
            items.Add(new BackedUpItem(folder, IsLink: false, 0, default));
            return folder.EnumerateFileSystemInfos("*", AllEntries).Sum(child => Collect(child, items));
        }

        var file = (FileInfo)info;
        file.Refresh();
        items.Add(new BackedUpItem(file, IsLink: false, file.Length, file.LastWriteTimeUtc));
        return file.Length;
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
