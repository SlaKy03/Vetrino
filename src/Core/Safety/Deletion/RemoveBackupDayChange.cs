using System.Globalization;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>
/// Removes one day folder of Vetrino's own backups (<c>Backups\2026-12-01</c>), once it is older than
/// <see cref="BackupStore.KeepDays"/> (the retention the user chose). Nothing else in Vetrino's folders can be removed this way, and there is
/// no backup of a backup: the deletions it covered can no longer be undone.
/// </summary>
public sealed class RemoveBackupDayChange : IChange
{
    private readonly BackupStore _store;

    internal RemoveBackupDayChange(string folder, BackupStore store)
    {
        _store = store;
        Target = Path.GetFullPath(folder);
    }

    public ChangeKind Kind => ChangeKind.DeleteFolder;

    public string Target { get; }

    public ChangeCheck Check()
    {
        if (!string.Equals(Path.GetDirectoryName(Target), Path.GetFullPath(_store.Directory), StringComparison.OrdinalIgnoreCase)
            || !BackupStore.TryParseDay(Path.GetFileName(Target), out var day))
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.CleanupReasonNotBackupDay));
        }

        if (!_store.IsOld(day))
        {
            return ChangeCheck.Blocked(Text.Format(TextKeys.CleanupReasonBackupTooNew, _store.KeepDays));
        }

        if (!Directory.Exists(Target))
        {
            return ChangeCheck.NotFound(Text.Get(TextKeys.SafetyReasonNotFound));
        }

        return new DirectoryInfo(Target).Attributes.HasFlag(FileAttributes.ReparsePoint)
            ? ChangeCheck.Blocked(Text.Format(TextKeys.SafetyReasonThroughLink, Target))
            : ChangeCheck.Ready;
    }

    public string? Apply()
    {
        var freed = FileSystemOperations.DeleteWithoutBackup(new DirectoryInfo(Target));
        return Text.Format(TextKeys.CleanupDetailBackupRemoved, ByteSize.Format(freed, CultureInfo.CurrentCulture));
    }
}
