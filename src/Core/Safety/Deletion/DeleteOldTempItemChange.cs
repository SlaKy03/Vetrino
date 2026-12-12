using Vetrino.Core.Cleanup;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>
/// Deletes one entry of a Temp folder that nothing has created or changed for <see cref="TempRules.NoBackupAge"/>,
/// without a backup: a temporary file left that long is not used any more, and a zip of it would keep the space
/// it is meant to free. Only entries directly inside a Temp folder are accepted, the protected paths are still
/// checked, and the age and "not in use" are checked again right before the deletion.
/// </summary>
public sealed class DeleteOldTempItemChange : IIrreversibleChange
{
    private readonly ProtectedPaths _protection;
    private readonly string _tempFolder;
    private readonly DateTime _cutoffUtc;

    internal DeleteOldTempItemChange(string path, string tempFolder, DateTime cutoffUtc, ProtectedPaths protection)
    {
        _protection = protection;
        _tempFolder = PathRules.TryCanonical(tempFolder) ?? tempFolder;
        _cutoffUtc = cutoffUtc;
        _protection.Check(path, out var canonical);
        Target = canonical ?? path;
        Kind = Directory.Exists(Target) ? ChangeKind.DeleteFolder : ChangeKind.DeleteFile;
    }

    public ChangeKind Kind { get; }

    public string Target { get; }

    public string Warning => Text.Get(TextKeys.CleanupTempWarning);

    /// <summary>
    /// True for a folder that is a Temp folder by its name (<c>Temp</c>, <c>TMP</c>, ...). A Temp variable that
    /// points to another folder, such as a data folder, never gets its content deleted without a backup.
    /// </summary>
    internal static bool IsTempFolder(string folder)
    {
        var name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return name.EndsWith("temp", StringComparison.OrdinalIgnoreCase) || name.EndsWith("tmp", StringComparison.OrdinalIgnoreCase);
    }

    public ChangeCheck Check()
    {
        if (!IsTempFolder(_tempFolder) || !string.Equals(Path.GetDirectoryName(Target), _tempFolder, StringComparison.OrdinalIgnoreCase))
        {
            return ChangeCheck.Blocked(Text.Format(TextKeys.CleanupReasonNotTemp, _tempFolder));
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

        if (Find() is not { } item)
        {
            return ChangeCheck.NotFound(Text.Get(TextKeys.SafetyReasonNotFound));
        }

        return TempRules.IsOldAndUnused(item, _cutoffUtc)
            ? ChangeCheck.Ready
            : ChangeCheck.Blocked(Text.Get(TextKeys.CleanupReasonTempInUse));
    }

    public string? Apply()
    {
        var item = Find() ?? throw new FileNotFoundException(Text.Get(TextKeys.SafetyReasonNotFound), Target);
        var freed = FileSystemOperations.DeleteWithoutBackup(item);
        return Text.Format(TextKeys.CleanupDetailTempNoBackup, ByteSize.Format(freed, System.Globalization.CultureInfo.CurrentCulture));
    }

    // Without following a link at the end: a link is deleted as a link.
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

        return attributes.HasFlag(FileAttributes.Directory) ? new DirectoryInfo(Target) : new FileInfo(Target);
    }
}
