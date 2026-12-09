using Vetrino.Core.Events;

namespace Vetrino.Cli.Tests;

/// <summary>A source with one blue screen and one recurring error, for the command tests.</summary>
internal sealed class FakeEventSource : IEventSource
{
    public DateTimeOffset? LastSince { get; private set; }

    public EventReadResult Read(DateTimeOffset since, int maxPerLog)
    {
        LastSince = since;
        var now = DateTimeOffset.Now;
        List<LogEvent> events =
        [
            new(now.AddDays(-1), "System", "Microsoft-Windows-WER-SystemErrorReporting", 1001, EventSeverity.Error,
                "The computer has rebooted from a bugcheck.  The bugcheck was: 0x00000124 (0x0000000000000000)."),
            new(now.AddHours(-5), "System", "SomeVendor", 77, EventSeverity.Error, "It broke"),
            new(now.AddHours(-6), "System", "SomeVendor", 77, EventSeverity.Error, "It broke"),
            new(now.AddHours(-7), "System", "SomeVendor", 77, EventSeverity.Error, "It broke"),
        ];
        return new EventReadResult(events, false, []);
    }
}
