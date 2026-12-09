namespace Vetrino.Core.Events;

/// <summary>One thing inside a finding: a stop code, a crashing program or an event, with how often it happened.</summary>
public sealed record FindingItem(string Name, int Count, DateTimeOffset Last, uint? StopCode = null);

/// <summary>A known kind of problem and the events that show it.</summary>
public sealed record EventFinding(
    EventTopic Topic,
    int Count,
    DateTimeOffset First,
    DateTimeOffset Last,
    IReadOnlyList<FindingItem> Items);

/// <summary>An error that no rule explains but that keeps coming back.</summary>
public sealed record RecurringError(string Provider, int Id, int Count, DateTimeOffset Last, string? Sample);

/// <summary>The result of reading the event logs: what was found in the period.</summary>
public sealed record EventDiagnosis(
    DateTimeOffset From,
    DateTimeOffset To,
    int Days,
    int EventsExamined,
    bool Truncated,
    IReadOnlyList<EventFinding> Findings,
    IReadOnlyList<RecurringError> Recurring,
    IReadOnlyList<string> Problems);
