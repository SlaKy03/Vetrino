using System.Runtime.Versioning;
using Vetrino.Core.Events;
using Vetrino.Core.Events.Windows;

namespace Vetrino.Core.Tests.Events;

[SupportedOSPlatform("windows")]
public class WindowsEventSourceTests
{
    [Fact]
    public void BuildQuery_FiltersLevelsAndTimeInUtc()
    {
        var query = WindowsEventSource.BuildQuery(new DateTimeOffset(2026, 12, 8, 22, 30, 5, TimeSpan.FromHours(1)));

        Assert.Equal(
            "*[System[(Level=1 or Level=2 or Level=3) and TimeCreated[@SystemTime>='2026-12-08T21:30:05.000Z']]]",
            query);
    }

    [Fact]
    public void Read_OnWindows_ReturnsRecentWarningsAndErrors()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var since = DateTimeOffset.Now.AddDays(-30);

        var result = new WindowsEventSource().Read(since, 200);

        // A runner may have a quiet log, so only the shape of what was read is checked.
        Assert.Empty(result.Problems);
        Assert.All(result.Events, e =>
        {
            Assert.True(e.Time >= since.AddMinutes(-1));
            Assert.Contains(e.Log, WindowsEventSource.Logs);
            Assert.False(string.IsNullOrEmpty(e.Provider));
        });
        Assert.True(result.Events.Zip(result.Events.Skip(1), (a, b) => a.Time >= b.Time).All(ordered => ordered), "Newest first");
    }

    [Fact]
    public void Collect_OnWindows_GivesADiagnosis()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var diagnosis = EventAnalyzer.Collect(new WindowsEventSource(), 7);

        Assert.Empty(diagnosis.Problems);
        Assert.Equal(7, diagnosis.Days);
        Assert.All(EventsView(diagnosis), row => Assert.False(string.IsNullOrWhiteSpace(row)));
    }

    private static IEnumerable<string> EventsView(EventDiagnosis diagnosis) =>
        new EventsViewBuilder().Build(diagnosis).SelectMany(s => s.Rows).Select(r => r.Label + r.Value);

    [Fact]
    public void Read_ZeroLimit_Throws()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Throws<ArgumentOutOfRangeException>(() => new WindowsEventSource().Read(DateTimeOffset.Now, 0));
    }
}
