using Vetrino.Core.Events;

namespace Vetrino.Core.Tests.Events;

public class EventAnalyzerTests
{
    private static EventDiagnosis Analyze(params LogEvent[] events) =>
        EventAnalyzer.Analyze(EventSamples.Read(events), EventSamples.Now, 30);

    [Fact]
    public void NoEvents_NoFindings()
    {
        var diagnosis = Analyze();

        Assert.Empty(diagnosis.Findings);
        Assert.Empty(diagnosis.Recurring);
        Assert.Equal(0, diagnosis.EventsExamined);
        Assert.Equal(30, diagnosis.Days);
    }

    [Fact]
    public void BlueScreens_AreGroupedByStopCode()
    {
        var diagnosis = Analyze(
            EventSamples.BlueScreen("0x000000d1", 2),
            EventSamples.BlueScreen("0x000000D1", 5),
            EventSamples.BlueScreen("0x0000001a", 1));

        var finding = Assert.Single(diagnosis.Findings);
        Assert.Equal(EventTopic.BlueScreen, finding.Topic);
        Assert.Equal(3, finding.Count);
        Assert.Equal(EventSamples.Now.AddDays(-5), finding.First);
        Assert.Equal(EventSamples.Now.AddDays(-1), finding.Last);

        Assert.Equal(2, finding.Items.Count);
        Assert.Equal("0x000000D1", finding.Items[0].Name);
        Assert.Equal(2, finding.Items[0].Count);
        Assert.Equal(0xD1u, finding.Items[0].StopCode);
        Assert.Equal("0x0000001A", finding.Items[1].Name);
    }

    [Fact]
    public void BlueScreen_WithoutReadableCode_IsStillReported()
    {
        var diagnosis = Analyze(EventSamples.At("Microsoft-Windows-WER-SystemErrorReporting", 1001, message: null));

        var item = Assert.Single(Assert.Single(diagnosis.Findings).Items);
        Assert.Null(item.StopCode);
        Assert.Contains("1001", item.Name, StringComparison.Ordinal);
    }

    [Fact]
    public void Findings_FollowTheOrderOfTheTopics()
    {
        var diagnosis = Analyze(
            EventSamples.At("Service Control Manager", 7034),
            EventSamples.At("disk", 7),
            EventSamples.At("Microsoft-Windows-Kernel-Power", 41, severity: EventSeverity.Critical));

        Assert.Equal(
            new[] { EventTopic.UnexpectedShutdown, EventTopic.Disk, EventTopic.Service },
            diagnosis.Findings.Select(f => f.Topic).ToArray());
    }

    [Fact]
    public void ApplicationCrashes_AreGroupedByProgram()
    {
        const string Crash = "Faulting application name: {0}, version: 1.0.0.0, time stamp: 0x1\nFaulting module name: x.dll";
        var diagnosis = Analyze(
            EventSamples.At("Application Error", 1000, 1, message: string.Format(null, Crash, "chrome.exe"), log: "Application"),
            EventSamples.At("Application Error", 1000, 2, message: string.Format(null, Crash, "chrome.exe"), log: "Application"),
            EventSamples.At("Application Error", 1000, 3, message: string.Format(null, Crash, "outlook.exe"), log: "Application"),
            EventSamples.At("Application Hang", 1002, 4, message: "The program winword.exe version 16.0 stopped interacting with Windows", log: "Application"));

        var finding = Assert.Single(diagnosis.Findings);
        Assert.Equal(EventTopic.Application, finding.Topic);
        Assert.Equal(4, finding.Count);
        Assert.Equal(
            new[] { "chrome.exe", "outlook.exe", "winword.exe" },
            finding.Items.Select(i => i.Name).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(2, finding.Items.Single(i => i.Name == "chrome.exe").Count);
    }

    [Fact]
    public void ApplicationCrash_InAnotherLanguage_FallsBackToProviderAndId()
    {
        var diagnosis = Analyze(EventSamples.At("Application Error", 1000, message: "Nome dell'applicazione che ha generato l'errore: chrome.exe"));

        Assert.Equal("Application Error (1000)", Assert.Single(Assert.Single(diagnosis.Findings).Items).Name);
    }

    [Fact]
    public void EventsOlderThanThePeriod_AreIgnored()
    {
        var diagnosis = Analyze(EventSamples.BlueScreen("0x000000d1", 31), EventSamples.BlueScreen("0x000000d1", 29));

        Assert.Equal(1, Assert.Single(diagnosis.Findings).Count);
        Assert.Equal(1, diagnosis.EventsExamined);
    }

    [Fact]
    public void Recurring_NeedsAtLeastThreeErrors()
    {
        var diagnosis = Analyze(
            EventSamples.At("SomeVendor", 5, 1),
            EventSamples.At("SomeVendor", 5, 2),
            EventSamples.At("OtherVendor", 9, 1),
            EventSamples.At("OtherVendor", 9, 2),
            EventSamples.At("OtherVendor", 9, 3, message: "Something failed\r\nsecond line"));

        var recurring = Assert.Single(diagnosis.Recurring);
        Assert.Equal("OtherVendor", recurring.Provider);
        Assert.Equal(9, recurring.Id);
        Assert.Equal(3, recurring.Count);
        Assert.Equal(EventSamples.Now.AddDays(-1), recurring.Last);
    }

    [Fact]
    public void Recurring_IgnoresWarningsNoiseAndKnownProblems()
    {
        var events = Enumerable.Range(0, 5)
            .SelectMany(i => new[]
            {
                EventSamples.At("SomeVendor", 5, i, EventSeverity.Warning),
                EventSamples.At("Microsoft-Windows-DistributedCOM", 10016, i),
                EventSamples.At("disk", 7, i),
            })
            .ToArray();

        var diagnosis = Analyze(events);

        Assert.Empty(diagnosis.Recurring);
        Assert.Equal(EventTopic.Disk, Assert.Single(diagnosis.Findings).Topic);
    }

    [Fact]
    public void Recurring_IsSortedByCountAndLimited()
    {
        var events = new List<LogEvent>();
        for (var provider = 0; provider < 15; provider++)
        {
            for (var n = 0; n < 3 + provider; n++)
            {
                events.Add(EventSamples.At($"Vendor{provider}", 1, 1));
            }
        }

        var diagnosis = Analyze([.. events]);

        Assert.Equal(EventAnalyzer.MaxRecurring, diagnosis.Recurring.Count);
        Assert.Equal("Vendor14", diagnosis.Recurring[0].Provider);
        Assert.True(diagnosis.Recurring.Zip(diagnosis.Recurring.Skip(1), (a, b) => a.Count >= b.Count).All(x => x));
    }

    [Fact]
    public void Sample_IsTheFirstLineAndIsShortened()
    {
        var diagnosis = Analyze(
            EventSamples.At("SomeVendor", 5, 3),
            EventSamples.At("SomeVendor", 5, 2),
            EventSamples.At("SomeVendor", 5, 1, message: "\r\n" + new string('x', 400)));

        var sample = Assert.Single(diagnosis.Recurring).Sample;
        Assert.NotNull(sample);
        Assert.Equal(EventAnalyzer.SampleLength, sample.Length);
        Assert.EndsWith("…", sample, StringComparison.Ordinal);
    }

    [Fact]
    public void ProblemsAndTruncation_AreCarriedOver()
    {
        var read = new EventReadResult([], true, ["Application: access denied"]);

        var diagnosis = EventAnalyzer.Analyze(read, EventSamples.Now, 7);

        Assert.True(diagnosis.Truncated);
        Assert.Equal("Application: access denied", Assert.Single(diagnosis.Problems));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(366)]
    public void Days_OutOfRange_Throws(int days)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EventAnalyzer.Analyze(EventSamples.Read(), EventSamples.Now, days));
    }

    [Fact]
    public void Collect_AsksTheSourceForThePeriod()
    {
        var source = new FakeEventSource();
        var time = new FixedTime(EventSamples.Now);

        EventAnalyzer.Collect(source, 10, time);

        Assert.Equal(EventSamples.Now.AddDays(-10), source.LastSince);
        Assert.Equal(EventAnalyzer.MaxEventsPerLog, source.LastMax);
    }

    [Fact]
    public void Collect_WhenTheSourceFails_ReportsAProblem()
    {
        var diagnosis = EventAnalyzer.Collect(new FakeEventSource(failure: new InvalidOperationException("boom")), 5);

        Assert.Equal("boom", Assert.Single(diagnosis.Problems));
        Assert.Empty(diagnosis.Findings);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
