using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Runtime.Versioning;

namespace Vetrino.Core.Events.Windows;

/// <summary>
/// Reads the System and Application logs. Only warnings, errors and critical events
/// are requested and nothing is ever written, cleared or exported.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsEventSource : IEventSource
{
    internal static readonly string[] Logs = ["System", "Application"];

    private const int MaxMessageLength = 1000;

    public EventReadResult Read(DateTimeOffset since, int maxPerLog)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxPerLog, 1);

        var events = new List<LogEvent>();
        var problems = new List<string>();
        var truncated = false;

        foreach (var log in Logs)
        {
            try
            {
                truncated |= ReadLog(log, since, maxPerLog, events);
            }
            catch (Exception ex) when (ex is EventLogException or UnauthorizedAccessException)
            {
                problems.Add($"{log}: {ex.Message}");
            }
        }

        events.Sort((a, b) => b.Time.CompareTo(a.Time));
        return new EventReadResult(events, truncated, problems);
    }

    /// <summary>The query that selects warnings, errors and critical events from a point in time.</summary>
    internal static string BuildQuery(DateTimeOffset since)
    {
        var utc = since.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        return $"*[System[(Level=1 or Level=2 or Level=3) and TimeCreated[@SystemTime>='{utc}']]]";
    }

    /// <returns><see langword="true"/> when more events were available than the limit allowed.</returns>
    private static bool ReadLog(string log, DateTimeOffset since, int max, List<LogEvent> events)
    {
        var query = new EventLogQuery(log, PathType.LogName, BuildQuery(since)) { ReverseDirection = true };
        using var reader = new EventLogReader(query);

        var count = 0;
        while (reader.ReadEvent() is { } record)
        {
            using (record)
            {
                if (count == max)
                {
                    return true;
                }

                if (ToLogEvent(log, record) is { } logEvent)
                {
                    events.Add(logEvent);
                }

                count++;
            }
        }

        return false;
    }

    private static LogEvent? ToLogEvent(string log, EventRecord record)
    {
        if (record.TimeCreated is not { } created || record.Level is not { } level || level is < 1 or > 3)
        {
            return null;
        }

        return new LogEvent(
            new DateTimeOffset(created),
            log,
            record.ProviderName ?? string.Empty,
            record.Id,
            (EventSeverity)level,
            ReadMessage(record));
    }

    private static string? ReadMessage(EventRecord record)
    {
        string? text;
        try
        {
            text = record.FormatDescription();
        }
        catch (EventLogException)
        {
            // The program that wrote the event is gone, so its message text is not available.
            text = null;
        }

        // Without the message text the raw values still carry the stop code of a blue screen.
        text ??= string.Join(' ', record.Properties.Select(p => Convert.ToString(p.Value, CultureInfo.InvariantCulture)));

        text = text.Trim();
        if (text.Length == 0)
        {
            return null;
        }

        return text.Length <= MaxMessageLength ? text : text[..MaxMessageLength];
    }
}
