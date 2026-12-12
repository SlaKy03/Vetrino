namespace Vetrino.Core.Safety.Logging;

/// <summary>A file or folder that Vetrino deleted after saving it in a zip backup, as the activity log records it.</summary>
public sealed record RestorableItem(DateTimeOffset Time, string Target, string ZipPath, string Action)
{
    /// <summary>
    /// The deletions of the log that have a zip backup in <paramref name="backupDirectory"/>, newest first. The
    /// backup is found in the detail of the line, whatever language it was written in.
    /// </summary>
    public static IReadOnlyList<RestorableItem> FromLog(IEnumerable<ActionLogEntry> entries, string backupDirectory)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return [.. entries
            .Where(e => e.Mode == ExecutionMode.Apply
                && e.Outcome == ChangeOutcome.Applied
                && e.Kind is ChangeKind.DeleteFile or ChangeKind.DeleteFolder)
            .Select(e => (Entry: e, Zip: ZipIn(e.Detail, backupDirectory)))
            .Where(x => x.Zip is not null)
            .Select(x => new RestorableItem(x.Entry.Time, x.Entry.Target, x.Zip!, x.Entry.Action))
            .OrderByDescending(i => i.Time)];
    }

    /// <summary>The path of a zip inside <paramref name="backupDirectory"/> written in <paramref name="detail"/>, or null.</summary>
    internal static string? ZipIn(string? detail, string backupDirectory)
    {
        if (string.IsNullOrEmpty(detail) || string.IsNullOrEmpty(backupDirectory))
        {
            return null;
        }

        var start = detail.IndexOf(backupDirectory.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return null;
        }

        var end = detail.IndexOf(".zip", start, StringComparison.OrdinalIgnoreCase);
        return end < 0 ? null : detail[start..(end + 4)];
    }
}
