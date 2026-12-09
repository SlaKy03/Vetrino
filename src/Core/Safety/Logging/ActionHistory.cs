namespace Vetrino.Core.Safety.Logging;

/// <summary>Rebuilds the runs of past days from the action log, for the report.</summary>
public static class ActionHistory
{
    /// <summary>Groups log entries into runs, in the order they were written.</summary>
    public static IReadOnlyList<RunReport> ToRuns(IEnumerable<ActionLogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        return
        [
            .. entries
                .GroupBy(e => e.RunId)
                .Select(g => new RunReport(
                    g.First().Action,
                    g.First().Mode,
                    [.. g.Select(e => new ChangeResult(e.Kind, e.Target, e.Outcome, e.Detail))])),
        ];
    }

    /// <summary>Reads the log files of today and of the days before it, so <paramref name="days"/> days are covered.</summary>
    public static IReadOnlyList<RunReport> Load(JsonLinesActionLog log, int days, DateTimeOffset now) =>
        ToRuns(LoadEntries(log, days, now));

    /// <summary>The entries of the same days as <see cref="Load"/>, oldest first.</summary>
    public static IReadOnlyList<ActionLogEntry> LoadEntries(JsonLinesActionLog log, int days, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(log);

        var entries = new List<ActionLogEntry>();
        for (var i = days - 1; i >= 0; i--)
        {
            var file = log.FileFor(now.AddDays(-i));
            if (File.Exists(file))
            {
                entries.AddRange(JsonLinesActionLog.ReadFile(file));
            }
        }

        return [.. entries.OrderBy(e => e.Time)];
    }
}
