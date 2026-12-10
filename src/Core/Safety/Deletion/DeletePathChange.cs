using Vetrino.Core.Localization;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>
/// Deletes one file or folder after checking the protected paths and saving a
/// zip backup. If the backup fails, nothing is deleted.
/// </summary>
public sealed class DeletePathChange : IChange
{
    private readonly ProtectedPaths _protection;
    private readonly BackupStore _backups;

    internal DeletePathChange(string path, ProtectedPaths protection, BackupStore backups)
    {
        _protection = protection;
        _backups = backups;
        Target = path;

        // Invalid paths keep the text as typed and are never looked up on disk.
        _protection.Check(path, out var canonical);
        if (canonical is not null)
        {
            Target = canonical;
            Kind = Find() is DirectoryInfo ? ChangeKind.DeleteFolder : ChangeKind.DeleteFile;
        }
    }

    public ChangeKind Kind { get; }

    public string Target { get; }

    public ChangeCheck Check()
    {
        var verdict = _protection.Check(Target, out _);
        if (!verdict.IsAllowed)
        {
            return ChangeCheck.Blocked(verdict.Reason!);
        }

        if (LocationProblem(Target) is { } problem)
        {
            return ChangeCheck.Blocked(problem);
        }

        return Find() is null ? ChangeCheck.NotFound(Text.Get(TextKeys.SafetyReasonNotFound)) : ChangeCheck.Ready;
    }

    public string? Apply()
    {
        var item = Find() ?? throw new FileNotFoundException(Text.Get(TextKeys.SafetyReasonNotFound), Target);

        var isLink = FileSystemOperations.IsLink(item);

        var zipPath = _backups.NewFile(Path.GetFileName(Target), ".zip");
        var saved = FileSystemOperations.Backup(item, zipPath);

        var detail = Text.Format(TextKeys.SafetyDetailBackup, zipPath);
        try
        {
            FileSystemOperations.Delete(saved);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Part of a folder may already be gone: say where its backup is.
            throw new IOException($"{ex.Message} {detail}.", ex);
        }

        return isLink ? $"{detail}. {Text.Get(TextKeys.SafetyDetailLinkOnly)}" : detail;
    }

    // The protected paths compare names. A link in one of the parent folders, or a network drive, can make a
    // harmless-looking name lead into a protected folder or onto another PC, so such paths are refused.
    internal static string? LocationProblem(string path)
    {
        var root = Path.GetPathRoot(path);
        if (OperatingSystem.IsWindows() && !string.IsNullOrEmpty(root) && new DriveInfo(root).DriveType == DriveType.Network)
        {
            return Text.Format(TextKeys.SafetyReasonNetworkDrive, root);
        }

        for (var parent = Path.GetDirectoryName(path); !string.IsNullOrEmpty(parent) && parent.Length > 3; parent = Path.GetDirectoryName(parent))
        {
            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(parent);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                continue;
            }

            if (attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                return Text.Format(TextKeys.SafetyReasonThroughLink, parent);
            }
        }

        return null;
    }

    // Finds the item without following links, so a broken link still counts.
    private FileSystemInfo? Find()
    {
        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(Target);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It exists but cannot be read: let Apply fail and record why.
            return new FileInfo(Target);
        }

        return attributes.HasFlag(FileAttributes.Directory) ? new DirectoryInfo(Target) : new FileInfo(Target);
    }
}
