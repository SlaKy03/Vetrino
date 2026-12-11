using System.Globalization;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Events;

/// <summary>One line of the events table: what happened, how often, when it last happened, and what it usually means.</summary>
public sealed record EventTableRow(
    string Kind,
    string Name,
    int Count,
    DateTimeOffset Last,
    string Cause,
    string Explanation,
    EventTopic? Topic = null,
    StopCause CauseKind = StopCause.Unknown);

/// <summary>
/// A filter above the events table: all lines (no topic, not recurring), one kind of problem, or the repeating errors.
/// </summary>
public sealed record EventFilterChoice(EventTopic? Topic, bool Recurring, string Label)
{
    public bool IsAll => Topic is null && !Recurring;

    /// <summary>Whether a line passes this filter and the typed text (kind, detail or cause; case ignored).</summary>
    public bool Matches(EventTableRow row, string text)
    {
        ArgumentNullException.ThrowIfNull(row);

        var kind = IsAll || (Recurring ? row.Topic is null : row.Topic == Topic);
        var search = text.Trim();
        return kind && (search.Length == 0
            || row.Kind.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || row.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || row.Cause.Contains(search, StringComparison.CurrentCultureIgnoreCase));
    }
}

/// <summary>
/// What the Details tab shows for a line: the title, how often and when it happened, the likely cause
/// (empty when it is not known) and what the problem means.
/// </summary>
public sealed record EventDetail(string Title, string Seen, string Cause, string Explanation);

/// <summary>One numbered line of the "What to do" panel; <see cref="Repair"/> is set when Vetrino can do the step.</summary>
public sealed record AdviceLine(int Number, string Text, Vetrino.Core.Repairs.RepairId? Repair);

/// <summary>
/// The pieces of the event log page: one tile per kind of problem (all of them, also those with nothing found,
/// so the grid never changes shape) and one table row per finding item or repeating error.
/// </summary>
public sealed class EventsTableBuilder(CultureInfo? culture = null)
{
    private readonly CultureInfo _culture = culture ?? CultureInfo.CurrentUICulture;

    public IReadOnlyList<DashboardTile> Tiles(EventDiagnosis diagnosis)
    {
        ArgumentNullException.ThrowIfNull(diagnosis);

        var tiles = new List<DashboardTile>();
        foreach (var topic in Enum.GetValues<EventTopic>())
        {
            var finding = diagnosis.Findings.FirstOrDefault(f => f.Topic == topic);
            var title = T(TitleKey(topic));
            if (finding is null)
            {
                tiles.Add(new DashboardTile(DashboardTileKind.Events, title, T(TextKeys.EventsTileNone), null, RowLevel.Good));
                continue;
            }

            tiles.Add(new DashboardTile(
                DashboardTileKind.Events,
                title,
                T(TextKeys.EventsTileTimes, finding.Count.ToString("N0", _culture)),
                T(TextKeys.EventsTileLast, finding.Last.ToString("g", _culture)),
                RowLevel.Warning));
        }

        return tiles;
    }

    /// <summary>"All" first, then one filter per kind of problem that was found, then the repeating errors if any.</summary>
    public IReadOnlyList<EventFilterChoice> Filters(EventDiagnosis diagnosis)
    {
        ArgumentNullException.ThrowIfNull(diagnosis);

        var filters = new List<EventFilterChoice> { new(null, false, T(TextKeys.EventsFilterAll)) };
        foreach (var topic in Enum.GetValues<EventTopic>())
        {
            if (diagnosis.Findings.FirstOrDefault(f => f.Topic == topic) is { } finding)
            {
                filters.Add(new EventFilterChoice(topic, false, T(TextKeys.EventsFilterCount, T(TitleKey(topic)), finding.Count.ToString("N0", _culture))));
            }
        }

        if (diagnosis.Recurring.Count > 0)
        {
            filters.Add(new EventFilterChoice(null, true, T(TextKeys.EventsFilterCount, T(TextKeys.EventsFilterRecurring), diagnosis.Recurring.Count.ToString("N0", _culture))));
        }

        return filters;
    }

    /// <summary>The kinds of problem with nothing found, in one line; empty when every kind has something.</summary>
    public string NothingFound(EventDiagnosis diagnosis)
    {
        ArgumentNullException.ThrowIfNull(diagnosis);

        var none = Enum.GetValues<EventTopic>()
            .Where(t => diagnosis.Findings.All(f => f.Topic != t))
            .Select(t => T(TitleKey(t)))
            .ToList();
        return none.Count == 0 ? string.Empty : T(TextKeys.EventsNothingFoundFor, string.Join(", ", none));
    }

    public IReadOnlyList<EventTableRow> Rows(EventDiagnosis diagnosis)
    {
        ArgumentNullException.ThrowIfNull(diagnosis);

        var rows = new List<EventTableRow>();
        foreach (var finding in diagnosis.Findings)
        {
            var kind = T(TitleKey(finding.Topic));
            var explanation = T(TextKey(finding.Topic));
            foreach (var item in finding.Items)
            {
                var info = finding.Topic == EventTopic.BlueScreen && item.StopCode is { } code ? StopCodes.Find(code) : null;
                var name = info is null ? item.Name : $"{item.Name} {info.Name}";
                var cause = info is null ? string.Empty : T(CauseKey(info.Cause));
                rows.Add(new EventTableRow(kind, name, item.Count, item.Last, cause, explanation, finding.Topic, info?.Cause ?? StopCause.Unknown));
            }
        }

        var recurring = T(TextKeys.EventsTableRecurring);
        foreach (var error in diagnosis.Recurring)
        {
            rows.Add(new EventTableRow(
                recurring,
                T(TextKeys.EventsRecurringLabel, error.Provider, error.Id),
                error.Count,
                error.Last,
                string.Empty,
                string.IsNullOrEmpty(error.Sample) ? T(TextKeys.EventsTableRecurringText) : error.Sample));
        }

        return rows;
    }

    /// <summary>The steps to try for a row, in order. Empty for a row without a known kind of problem.</summary>
    public IReadOnlyList<AdviceLine> Advice(EventTableRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        if (row.Topic is not { } topic)
        {
            return [];
        }

        return EventAdvice.For(topic, row.CauseKind)
            .Select((item, index) => new AdviceLine(index + 1, T(AdviceKey(item.Step)), item.Repair))
            .ToList();
    }

    /// <summary>
    /// The steps for every given line at once: each step once, in the order to do them (see <see cref="EventAdvice.Sequence"/>).
    /// Lines without a known kind of problem, such as repeating errors, add nothing.
    /// </summary>
    public IReadOnlyList<AdviceLine> AllAdvice(IEnumerable<EventTableRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        return EventAdvice.Combine(rows.Where(r => r.Topic is not null).Select(r => (Topic: r.Topic!.Value, Cause: r.CauseKind)))
            .Select((item, index) => new AdviceLine(index + 1, T(AdviceKey(item.Step)), item.Repair))
            .ToList();
    }

    /// <summary>The line under the title of the summary: how many lines and how many events they stand for.</summary>
    public string AllSeen(IEnumerable<EventTableRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var list = rows.ToList();
        return T(TextKeys.EventsAllSeen, list.Count.ToString("N0", _culture), list.Sum(r => (long)r.Count).ToString("N0", _culture));
    }

    /// <summary>Plain text for a ticket: every line of the table with how often it was seen, then the steps for all of them.</summary>
    public string AllCopyText(IEnumerable<EventTableRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var list = rows.ToList();
        var text = new System.Text.StringBuilder();
        text.AppendLine(T(TextKeys.EventsAllTitle));
        text.AppendLine(AllSeen(list));
        text.AppendLine();
        foreach (var row in list)
        {
            text.AppendLine($"{row.Kind}: {row.Name}: {Seen(row)}");
        }

        var lines = AllAdvice(list);
        if (lines.Count > 0)
        {
            text.AppendLine();
            text.AppendLine(T(TextKeys.AdviceTitle));
            foreach (var line in lines)
            {
                text.AppendLine(string.Create(_culture, $"{line.Number}. {line.Text}"));
            }
        }

        return text.ToString().TrimEnd();
    }

    /// <summary>The pieces of the Details tab for a line, each one on its own line there.</summary>
    public EventDetail Detail(EventTableRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        return new EventDetail(
            $"{row.Kind}: {row.Name}",
            T(TextKeys.EventsDetailSeen, row.Count.ToString("N0", _culture), row.Last.ToString("g", _culture)),
            string.IsNullOrEmpty(row.Cause) ? string.Empty : T(TextKeys.EventsDetailCause, row.Cause),
            row.Explanation);
    }

    /// <summary>The line under the problem's title: how often and when, and the likely cause when there is one.</summary>
    public string Seen(EventTableRow row)
    {
        var detail = Detail(row);
        return detail.Cause.Length == 0 ? detail.Seen : detail.Seen + " · " + detail.Cause;
    }

    /// <summary>
    /// Which line of a freshly built table to select: the one that was selected before when it is still there,
    /// otherwise the first, so the Details tab always has a problem to describe. -1 for an empty table.
    /// </summary>
    public int SelectedIndex(IReadOnlyList<EventTableRow> rows, EventTableRow? previous)
    {
        ArgumentNullException.ThrowIfNull(rows);

        if (previous is not null)
        {
            for (var i = 0; i < rows.Count; i++)
            {
                if (rows[i] == previous)
                {
                    return i;
                }
            }
        }

        return rows.Count > 0 ? 0 : -1;
    }

    /// <summary>Plain text for a ticket: the problem, how often, what it means and the steps to try.</summary>
    public string CopyText(EventTableRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        var text = new System.Text.StringBuilder();
        text.AppendLine($"{row.Kind}: {row.Name}");
        text.AppendLine(Seen(row));
        if (!string.IsNullOrWhiteSpace(row.Explanation))
        {
            text.AppendLine(row.Explanation);
        }

        var lines = Advice(row);
        if (lines.Count > 0)
        {
            text.AppendLine();
            text.AppendLine(T(TextKeys.AdviceTitle));
            foreach (var line in lines)
            {
                text.AppendLine(string.Create(_culture, $"{line.Number}. {line.Text}"));
            }
        }

        return text.ToString().TrimEnd();
    }

    private static string AdviceKey(AdviceStep step) => step switch
    {
        AdviceStep.Backup => TextKeys.AdviceBackup,
        AdviceStep.RestorePoint => TextKeys.AdviceRestorePoint,
        AdviceStep.ComponentStore => TextKeys.AdviceComponentStore,
        AdviceStep.SystemFiles => TextKeys.AdviceSystemFiles,
        AdviceStep.MemoryTest => TextKeys.AdviceMemoryTest,
        AdviceStep.DiskCheck => TextKeys.AdviceDiskCheck,
        AdviceStep.Drivers => TextKeys.AdviceDrivers,
        AdviceStep.GraphicsDriver => TextKeys.AdviceGraphicsDriver,
        AdviceStep.PowerAndHeat => TextKeys.AdvicePowerAndHeat,
        AdviceStep.RemoveNewHardware => TextKeys.AdviceRemoveNewHardware,
        AdviceStep.WindowsUpdates => TextKeys.AdviceWindowsUpdates,
        AdviceStep.ResetWindowsUpdate => TextKeys.AdviceResetWindowsUpdate,
        AdviceStep.RestartService => TextKeys.AdviceRestartService,
        AdviceStep.ReinstallApp => TextKeys.AdviceReinstallApp,
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, null),
    };

    private static string TitleKey(EventTopic topic) => topic switch
    {
        EventTopic.BlueScreen => TextKeys.EventsBlueScreenTitle,
        EventTopic.UnexpectedShutdown => TextKeys.EventsShutdownTitle,
        EventTopic.Disk => TextKeys.EventsDiskTitle,
        EventTopic.Hardware => TextKeys.EventsHardwareTitle,
        EventTopic.Driver => TextKeys.EventsDriverTitle,
        EventTopic.Graphics => TextKeys.EventsGraphicsTitle,
        EventTopic.Service => TextKeys.EventsServiceTitle,
        EventTopic.Application => TextKeys.EventsApplicationTitle,
        EventTopic.Update => TextKeys.EventsUpdateTitle,
        _ => throw new ArgumentOutOfRangeException(nameof(topic), topic, null),
    };

    private static string TextKey(EventTopic topic) => topic switch
    {
        EventTopic.BlueScreen => TextKeys.EventsBlueScreenText,
        EventTopic.UnexpectedShutdown => TextKeys.EventsShutdownText,
        EventTopic.Disk => TextKeys.EventsDiskText,
        EventTopic.Hardware => TextKeys.EventsHardwareText,
        EventTopic.Driver => TextKeys.EventsDriverText,
        EventTopic.Graphics => TextKeys.EventsGraphicsText,
        EventTopic.Service => TextKeys.EventsServiceText,
        EventTopic.Application => TextKeys.EventsApplicationText,
        EventTopic.Update => TextKeys.EventsUpdateText,
        _ => throw new ArgumentOutOfRangeException(nameof(topic), topic, null),
    };

    private static string CauseKey(StopCause cause) => cause switch
    {
        StopCause.Driver => TextKeys.EventsCauseDriver,
        StopCause.Memory => TextKeys.EventsCauseMemory,
        StopCause.Disk => TextKeys.EventsCauseDisk,
        StopCause.Graphics => TextKeys.EventsCauseGraphics,
        StopCause.Hardware => TextKeys.EventsCauseHardware,
        StopCause.SystemFiles => TextKeys.EventsCauseSystemFiles,
        StopCause.Power => TextKeys.EventsCausePower,
        StopCause.Manual => TextKeys.EventsCauseManual,
        _ => TextKeys.EventsCauseUnknown,
    };

    private string T(string key, params object?[] args) =>
        args.Length == 0 ? Text.Get(key, _culture) : string.Format(_culture, Text.Get(key, _culture), args);
}
