using Vetrino.Core.Events;

namespace Vetrino.Core.Tests.Events;

/// <summary>Builds the events used by the diagnosis tests.</summary>
internal static class EventSamples
{
    public static readonly DateTimeOffset Now = new(2026, 12, 8, 22, 30, 0, TimeSpan.Zero);

    public static LogEvent At(
        string provider,
        int id,
        double daysAgo = 1,
        EventSeverity severity = EventSeverity.Error,
        string? message = null,
        string log = "System") =>
        new(Now.AddDays(-daysAgo), log, provider, id, severity, message);

    public static LogEvent BlueScreen(string code, double daysAgo = 1) =>
        At(
            "Microsoft-Windows-WER-SystemErrorReporting",
            1001,
            daysAgo,
            EventSeverity.Error,
            $"The computer has rebooted from a bugcheck.  The bugcheck was: {code} (0x0000000000000000, 0x0000000000000002, 0x0000000000000000, 0xfffff80012345678).");

    public static EventReadResult Read(params LogEvent[] events) => new(events, false, []);
}

/// <summary>A source that returns a fixed result, or fails.</summary>
internal sealed class FakeEventSource(EventReadResult? result = null, Exception? failure = null) : IEventSource
{
    public DateTimeOffset? LastSince { get; private set; }

    public int? LastMax { get; private set; }

    public EventReadResult Read(DateTimeOffset since, int maxPerLog)
    {
        LastSince = since;
        LastMax = maxPerLog;
        return failure is null ? result ?? new EventReadResult([], false, []) : throw failure;
    }
}
