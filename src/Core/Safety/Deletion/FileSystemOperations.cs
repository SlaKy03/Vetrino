using System.IO.Compression;

namespace Vetrino.Core.Safety.Deletion;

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
    /// Copies a file or a whole folder into a new zip. Fails, without deleting
    /// anything, if any file cannot be read.
    /// </summary>
    public static void Backup(FileSystemInfo item, string zipPath)
    {
        using var stream = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
        if (item is DirectoryInfo folder && !IsLink(folder))
        {
            AddFolder(zip, folder, folder.Name);
        }
        else if (!IsLink(item))
        {
            zip.CreateEntryFromFile(item.FullName, item.Name, CompressionLevel.Fastest);
        }
        else
        {
            AddLinkNote(zip, item, item.Name);
        }
    }

    /// <summary>Deletes a file, a link or a folder with everything inside it.</summary>
    public static void Delete(FileSystemInfo item)
    {
        if (item is DirectoryInfo folder)
        {
            if (!IsLink(folder))
            {
                foreach (var child in folder.EnumerateFileSystemInfos("*", AllEntries))
                {
                    Delete(child);
                }
            }

            // For a junction or a folder link this removes only the link.
            ClearReadOnly(folder);
            folder.Delete(recursive: false);
        }
        else
        {
            ClearReadOnly(item);
            item.Delete();
        }
    }

    private static void AddFolder(ZipArchive zip, DirectoryInfo folder, string entryPath)
    {
        zip.CreateEntry(entryPath + "/");
        foreach (var child in folder.EnumerateFileSystemInfos("*", AllEntries))
        {
            var childPath = $"{entryPath}/{child.Name}";
            if (IsLink(child))
            {
                AddLinkNote(zip, child, childPath);
            }
            else if (child is DirectoryInfo subFolder)
            {
                AddFolder(zip, subFolder, childPath);
            }
            else
            {
                zip.CreateEntryFromFile(child.FullName, childPath, CompressionLevel.Fastest);
            }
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

    private static void ClearReadOnly(FileSystemInfo item)
    {
        // Never change attributes through a link: they could land on its target.
        if (!IsLink(item) && item.Attributes.HasFlag(FileAttributes.ReadOnly))
        {
            item.Attributes &= ~FileAttributes.ReadOnly;
        }
    }
}
