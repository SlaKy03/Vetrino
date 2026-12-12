using System.IO.Compression;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>
/// Puts a deleted file or folder back from the zip backup Vetrino made before deleting it, at the place it was
/// deleted from. Nothing is ever overwritten: when something with that name is there again, the restore is refused.
/// The content is unpacked next to the place first and moved into it at the end, so a failed restore leaves
/// nothing half-done in its place. Links were saved as notes only, so they are not put back.
/// </summary>
public sealed class RestoreBackupChange : IChange
{
    private const string LinkNote = ".link.txt";

    private readonly ProtectedPaths _protection;
    private readonly BackupStore _backups;

    internal RestoreBackupChange(string zipPath, string target, ProtectedPaths protection, BackupStore backups)
    {
        _protection = protection;
        _backups = backups;
        ZipPath = zipPath;
        _protection.Check(target, out var canonical);
        Target = canonical ?? target;
    }

    public ChangeKind Kind => ChangeKind.RestoreBackup;

    public string Target { get; }

    /// <summary>The backup the item comes from.</summary>
    public string ZipPath { get; }

    public ChangeCheck Check()
    {
        if (!IsInsideBackups(ZipPath) || !File.Exists(ZipPath))
        {
            return ChangeCheck.NotFound(Text.Format(TextKeys.RestoreReasonNoBackup, ZipPath));
        }

        var verdict = _protection.Check(Target, out _);
        if (!verdict.IsAllowed)
        {
            return ChangeCheck.Blocked(verdict.Reason!);
        }

        if (DeletePathChange.LocationProblem(Target) is { } problem)
        {
            return ChangeCheck.Blocked(problem);
        }

        return Path.Exists(Target)
            ? ChangeCheck.Blocked(Text.Get(TextKeys.RestoreReasonExists))
            : ChangeCheck.Ready;
    }

    public string? Apply()
    {
        var parent = Path.GetDirectoryName(Target) ?? throw new IOException(Text.Get(TextKeys.RestoreReasonExists));
        Directory.CreateDirectory(parent);

        var staging = Path.Combine(parent, $".{Path.GetFileName(Target)}.restoring-{Guid.NewGuid():N}");
        var skippedLinks = 0;
        try
        {
            using (var zip = ZipFile.OpenRead(ZipPath))
            {
                skippedLinks = Unpack(zip, staging);
            }

            if (Path.Exists(Target))
            {
                throw new IOException(Text.Get(TextKeys.RestoreReasonExists));
            }

            if (Directory.Exists(staging))
            {
                Directory.Move(staging, Target);
            }
            else if (File.Exists(staging))
            {
                File.Move(staging, Target);
            }
            else
            {
                // The backup held only the note of a link.
                throw new IOException(Text.Format(TextKeys.RestoreDetailLinks, skippedLinks));
            }
        }
        catch
        {
            TryRemove(staging);
            throw;
        }

        var detail = Text.Format(TextKeys.RestoreDetailDone, ZipPath);
        return skippedLinks > 0 ? $"{detail}. {Text.Format(TextKeys.RestoreDetailLinks, skippedLinks)}" : detail;
    }

    /// <summary>True when <paramref name="zipPath"/> is a zip inside Vetrino's own backups.</summary>
    internal bool IsInsideBackups(string zipPath)
    {
        var backups = PathRules.TryCanonical(_backups.Directory) ?? _backups.Directory;
        var zip = PathRules.TryCanonical(zipPath) ?? zipPath;
        return zip.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
            && zip.StartsWith(backups.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    // The backup holds one item: a file, or a folder whose entries start with its name. It is unpacked under the
    // staging name; every path is checked to stay inside it, whatever the zip says. Returns the links left out.
    private static int Unpack(ZipArchive zip, string staging)
    {
        var links = 0;
        var root = Path.GetFullPath(staging);
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            var slash = name.IndexOf('/', StringComparison.Ordinal);
            var rest = slash < 0 ? string.Empty : name[(slash + 1)..];
            if (name.EndsWith(LinkNote, StringComparison.OrdinalIgnoreCase))
            {
                links++;
                continue;
            }

            var destination = Path.GetFullPath(rest.Length == 0 ? root : Path.Combine(root, rest));
            if (destination != root && !destination.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException(Text.Format(TextKeys.RestoreReasonBadEntry, entry.FullName));
            }

            if (name.EndsWith('/'))
            {
                Directory.CreateDirectory(destination);
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                entry.ExtractToFile(destination, overwrite: false);
            }
        }

        return links;
    }

    private static void TryRemove(string staging)
    {
        try
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
            else if (File.Exists(staging))
            {
                File.Delete(staging);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // What was unpacked stays next to the place; the item itself was never put back half-done.
        }
    }
}
