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
