namespace Vetrino.Core.Events;

/// <summary>How serious an event is. Information and verbose events are never read.</summary>
public enum EventSeverity
{
    Critical = 1,
    Error = 2,
    Warning = 3,
}

/// <summary>One entry of a Windows event log, reduced to what the diagnosis needs.</summary>
public sealed record LogEvent(
    DateTimeOffset Time,
    string Log,
    string Provider,
    int Id,
    EventSeverity Severity,
    string? Message = null);

/// <summary>What a source returned: the events, whether the oldest were left out, and any log it could not read.</summary>
public sealed record EventReadResult(
    IReadOnlyList<LogEvent> Events,
    bool Truncated,
    IReadOnlyList<string> Problems);
