using System.Text.RegularExpressions;

namespace Vetrino.Core.Events;

/// <summary>
/// Reads the events of a source and groups them into findings. The analysis is
/// pure: the same events always give the same diagnosis.
/// </summary>
public static partial class EventAnalyzer
{
    public const int DefaultDays = 30;
    public const int MinDays = 1;
    public const int MaxDays = 365;

    /// <summary>The most events read from one log, so a huge log cannot exhaust the memory.</summary>
    public const int MaxEventsPerLog = 20_000;

    /// <summary>An error needs to appear at least this many times to count as recurring.</summary>
    public const int MinRecurring = 3;

    internal const int MaxRecurring = 10;
    internal const int MaxItemsPerFinding = 8;
    internal const int SampleLength = 160;

    [GeneratedRegex(@"Faulting application name:\s*([^,\r\n]+)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex FaultingApplication();

    [GeneratedRegex(@"The program\s+(\S+)\s+version", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex HungProgram();

    /// <summary>Reads the source, turning a failure into a reported problem instead of an exception.</summary>
    public static EventDiagnosis Collect(IEventSource source, int days = DefaultDays, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        CheckDays(days);

        var now = (time ?? TimeProvider.System).GetLocalNow();
        EventReadResult read;
        try
        {
            read = source.Read(now.AddDays(-days), MaxEventsPerLog);
        }
        catch (Exception ex)
        {
            read = new EventReadResult([], false, [ex.Message]);
        }

        return Analyze(read, now, days);
    }

    public static EventDiagnosis Analyze(EventReadResult read, DateTimeOffset now, int days)
    {
        ArgumentNullException.ThrowIfNull(read);
        CheckDays(days);

        var from = now.AddDays(-days);
        var events = read.Events.Where(e => e.Time >= from).ToList();

        var matched = new List<(EventTopic Topic, LogEvent Event)>();
        var unexplained = new List<LogEvent>();
        foreach (var logEvent in events)
        {
            if (EventRules.Match(logEvent) is { } topic)
            {
                matched.Add((topic, logEvent));
            }
            else if (logEvent.Severity <= EventSeverity.Error && !EventRules.IsNoise(logEvent))
            {
                unexplained.Add(logEvent);
            }
        }

        var findings = matched
            .GroupBy(m => m.Topic)
            .OrderBy(g => g.Key)
            .Select(g => new EventFinding(
                g.Key,
                g.Count(),
                g.Min(m => m.Event.Time),
                g.Max(m => m.Event.Time),
                Items(g.Key, g.Select(m => m.Event))))
            .ToList();

        return new EventDiagnosis(from, now, days, events.Count, read.Truncated, findings, Recurring(unexplained), read.Problems);
    }

    private static void CheckDays(int days)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, MinDays);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(days, MaxDays);
    }

    private static List<FindingItem> Items(EventTopic topic, IEnumerable<LogEvent> events) =>
        events
            .Select(e => (Describe: Describe(topic, e), e.Time))
            .GroupBy(x => x.Describe.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new FindingItem(g.First().Describe.Name, g.Count(), g.Max(x => x.Time), g.First().Describe.Code))
            .OrderByDescending(i => i.Count)
            .ThenByDescending(i => i.Last)
            .Take(MaxItemsPerFinding)
            .ToList();

    private static (string Name, uint? Code) Describe(EventTopic topic, LogEvent logEvent)
    {
        var fallback = $"{logEvent.Provider} ({logEvent.Id})";

        switch (topic)
        {
            case EventTopic.BlueScreen:
                return StopCodes.Extract(logEvent.Message) is { } code ? (StopCodes.Format(code), code) : (fallback, null);

            case EventTopic.Application:
                var name = ProgramName(logEvent.Message);
                return (name ?? fallback, null);

            default:
                return (fallback, null);
        }
    }

    private static string? ProgramName(string? message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return null;
        }

        var match = FaultingApplication().Match(message);
        if (!match.Success)
        {
            match = HungProgram().Match(message);
        }

        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    private static List<RecurringError> Recurring(List<LogEvent> unexplained) =>
        unexplained
            .GroupBy(e => (Provider: e.Provider.ToUpperInvariant(), e.Id))
            .Where(g => g.Count() >= MinRecurring)
            .Select(g =>
            {
                var latest = g.MaxBy(e => e.Time)!;
                return new RecurringError(latest.Provider, latest.Id, g.Count(), latest.Time, FirstLine(latest.Message));
            })
            .OrderByDescending(r => r.Count)
            .ThenByDescending(r => r.Last)
            .Take(MaxRecurring)
            .ToList();

    private static string? FirstLine(string? message)
    {
        var line = message?
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();

        if (string.IsNullOrEmpty(line))
        {
            return null;
        }

        return line.Length <= SampleLength ? line : line[..(SampleLength - 1)] + "…";
    }
}
