using System.Diagnostics;

namespace Vetrino.Core.Profiles;

/// <summary>The size of a folder and whether all of it could be read.</summary>
public sealed record FolderSizeResult(long Bytes, bool Complete);

/// <summary>
/// Measures a folder by adding up its files. It only reads. Folder links (junctions, symbolic links and cloud
/// placeholders) are not followed, so a profile's old compatibility links are not counted twice or in a loop, and a
/// file that lives only in the cloud does not count as space on this PC.
/// </summary>
public static class FolderSize
{
    /// <summary>
    /// Adds up the files below <paramref name="path"/>. Stops after <paramref name="budget"/> and says the result is
    /// partial. When <paramref name="cancellation"/> is cancelled the measuring stops and throws
    /// <see cref="OperationCanceledException"/> (the size read so far is not a result).
    /// </summary>
    public static FolderSizeResult Measure(string path, TimeSpan budget, CancellationToken cancellation = default)
    {
        var clock = Stopwatch.StartNew();
        long bytes = 0;
        var complete = true;
        var pending = new Stack<string>();
        pending.Push(path);

        while (pending.Count > 0)
        {
            cancellation.ThrowIfCancellationRequested();
            if (clock.Elapsed > budget)
            {
                return new FolderSizeResult(bytes, Complete: false);
            }

            var folder = pending.Pop();
            try
            {
                foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                {
                    if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    {
                        continue;
                    }

                    if (entry is FileInfo file)
                    {
                        bytes += file.Length;
                    }
                    else
                    {
                        pending.Push(entry.FullName);
                    }
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                complete = false;
            }
        }

        return new FolderSizeResult(bytes, complete);
    }
}
