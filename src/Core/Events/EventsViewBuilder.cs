using System.Globalization;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Events;

/// <summary>
/// Turns an <see cref="EventDiagnosis"/> into translated sections and rows, the
/// same shape the overview uses, so the window, the console and the HTML report
/// show it in the same way. Every known problem is a warning row.
/// </summary>
public sealed class EventsViewBuilder(CultureInfo? culture = null)
{
    private readonly CultureInfo _culture = culture ?? CultureInfo.CurrentUICulture;

    public IReadOnlyList<ViewSection> Build(EventDiagnosis diagnosis)
    {
        ArgumentNullException.ThrowIfNull(diagnosis);

        var rows = new List<ViewRow>
        {
            new(T(TextKeys.EventsPeriod), T(TextKeys.EventsPeriodValue, diagnosis.Days, diagnosis.EventsExamined.ToString("N0", _culture))),
        };

        foreach (var problem in diagnosis.Problems)
        {
            rows.Add(new ViewRow(T(TextKeys.EventsProblemLabel), T(TextKeys.EventsProblemValue, problem), RowLevel.Warning));
        }

        if (diagnosis.Truncated)
        {
            rows.Add(new ViewRow(T(TextKeys.EventsNoteLabel), T(TextKeys.EventsTruncated)));
        }

        if (diagnosis.Findings.Count == 0 && diagnosis.Problems.Count == 0)
        {
            rows.Add(new ViewRow(T(TextKeys.EventsNoProblemsLabel), T(TextKeys.EventsNoProblemsValue), RowLevel.Good));
        }

        foreach (var finding in diagnosis.Findings)
        {
            AddFinding(rows, finding);
        }

        var sections = new List<ViewSection> { new(T(TextKeys.EventsSectionDiagnosis), rows) };

        if (diagnosis.Recurring.Count > 0)
        {
            var recurring = diagnosis.Recurring
                .Select(r => new ViewRow(
                    T(TextKeys.EventsRecurringLabel, r.Provider, r.Id),
                    string.IsNullOrEmpty(r.Sample) ? Count(r.Count, r.Last) : $"{Count(r.Count, r.Last)}: {r.Sample}",
                    RowLevel.Warning))
                .ToList();
            sections.Add(new ViewSection(T(TextKeys.EventsSectionRecurring), recurring));
        }

        return sections;
    }

    private void AddFinding(List<ViewRow> rows, EventFinding finding)
    {
        var (titleKey, textKey) = finding.Topic switch
        {
            EventTopic.BlueScreen => (TextKeys.EventsBlueScreenTitle, TextKeys.EventsBlueScreenText),
            EventTopic.UnexpectedShutdown => (TextKeys.EventsShutdownTitle, TextKeys.EventsShutdownText),
            EventTopic.Disk => (TextKeys.EventsDiskTitle, TextKeys.EventsDiskText),
            EventTopic.Hardware => (TextKeys.EventsHardwareTitle, TextKeys.EventsHardwareText),
            EventTopic.Driver => (TextKeys.EventsDriverTitle, TextKeys.EventsDriverText),
            EventTopic.Graphics => (TextKeys.EventsGraphicsTitle, TextKeys.EventsGraphicsText),
            EventTopic.Service => (TextKeys.EventsServiceTitle, TextKeys.EventsServiceText),
            EventTopic.Application => (TextKeys.EventsApplicationTitle, TextKeys.EventsApplicationText),
            EventTopic.Update => (TextKeys.EventsUpdateTitle, TextKeys.EventsUpdateText),
            _ => throw new ArgumentOutOfRangeException(nameof(finding), finding.Topic, null),
        };

        rows.Add(new ViewRow(T(titleKey), $"{Count(finding.Count, finding.Last)}. {T(textKey)}", RowLevel.Warning));

        foreach (var item in finding.Items)
        {
            rows.Add(ItemRow(finding.Topic, item));
        }
    }

    private ViewRow ItemRow(EventTopic topic, FindingItem item)
    {
        var count = Count(item.Count, item.Last);
        if (topic != EventTopic.BlueScreen || item.StopCode is not { } code)
        {
            return new ViewRow(item.Name, count, RowLevel.Normal, IsDetail: true);
        }

        var info = StopCodes.Find(code);
        var label = info is null ? item.Name : $"{item.Name} {info.Name}";
        var cause = T(TextKeys.EventsCause, T(CauseKey(info?.Cause ?? StopCause.Unknown)));
        return new ViewRow(label, $"{count}. {cause}", RowLevel.Normal, IsDetail: true);
    }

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

    private string Count(int count, DateTimeOffset last) =>
        T(TextKeys.EventsCount, count.ToString("N0", _culture), last.ToString("g", _culture));

    private string T(string key, params object?[] args) =>
        args.Length == 0 ? Text.Get(key, _culture) : string.Format(_culture, Text.Get(key, _culture), args);
}
