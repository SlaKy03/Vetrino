using System.Globalization;
using Vetrino.Core.Events;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Tests.Events;

public class EventsViewBuilderTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    private static IReadOnlyList<ViewSection> Build(EventDiagnosis diagnosis) => new EventsViewBuilder(English).Build(diagnosis);

    private static EventDiagnosis Analyze(params LogEvent[] events) =>
        EventAnalyzer.Analyze(EventSamples.Read(events), EventSamples.Now, 30);

    private static IEnumerable<string> AllText(IEnumerable<ViewSection> sections) =>
        sections.SelectMany(s => s.Rows.SelectMany(r => new[] { r.Label, r.Value })).Append(sections.First().Title);

    [Fact]
    public void NoFindings_SaysNothingWasFound()
    {
        var sections = Build(Analyze());

        var section = Assert.Single(sections);
        Assert.Equal("Event log diagnosis", section.Title);
        Assert.Contains(section.Rows, r => r.Label == "Period" && r.Value == "Last 30 days, 0 events examined");
        Assert.Contains(section.Rows, r => r.Label == "No known problems" && r.Level == RowLevel.Good);
        Assert.DoesNotContain(section.Rows, r => r.Level == RowLevel.Warning);
    }

    [Fact]
    public void BlueScreen_ShowsCodeNameAndProbableCause()
    {
        var sections = Build(Analyze(EventSamples.BlueScreen("0x000000d1", 2), EventSamples.BlueScreen("0x000000d1", 3)));

        var rows = Assert.Single(sections).Rows;
        var title = Assert.Single(rows, r => r.Level == RowLevel.Warning);
        Assert.Equal("Blue screens (system crashes)", title.Label);
        Assert.StartsWith("2 time(s)", title.Value, StringComparison.Ordinal);

        var code = Assert.Single(rows, r => r.Label.Contains("DRIVER_IRQL_NOT_LESS_OR_EQUAL", StringComparison.Ordinal));
        Assert.StartsWith("0x000000D1 ", code.Label, StringComparison.Ordinal);
        Assert.Contains("Probable cause: a faulty, outdated or incompatible driver", code.Value, StringComparison.Ordinal);
        Assert.DoesNotContain(rows, r => r.Label == "No known problems");
    }

    [Fact]
    public void FindingItems_AreDetailRowsOfTheirFinding()
    {
        var rows = Assert.Single(Build(Analyze(EventSamples.BlueScreen("0x000000d1", 2)))).Rows;

        Assert.All(rows.Where(r => r.Level == RowLevel.Warning), r => Assert.False(r.IsDetail));
        Assert.Contains(rows, r => r.IsDetail && r.Label.Contains("DRIVER_IRQL_NOT_LESS_OR_EQUAL", StringComparison.Ordinal));
        Assert.False(rows[0].IsDetail);
    }

    [Fact]
    public void BlueScreen_WithUnlistedCode_StillShowsTheCode()
    {
        var sections = Build(Analyze(EventSamples.BlueScreen("0x0000ABCD")));

        var row = Assert.Single(Assert.Single(sections).Rows, r => r.Label == "0x0000ABCD");
        Assert.Contains("look it up", row.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadProblems_AreWarnings_AndNoBogusAllClear()
    {
        var diagnosis = EventAnalyzer.Analyze(new EventReadResult([], true, ["Boom"]), EventSamples.Now, 30);

        var rows = Assert.Single(Build(diagnosis)).Rows;
        Assert.Contains(rows, r => r.Label == "Log not read" && r.Value.Contains("Boom", StringComparison.Ordinal) && r.Level == RowLevel.Warning);
        Assert.Contains(rows, r => r.Label == "Note");
        Assert.DoesNotContain(rows, r => r.Label == "No known problems");
    }

    [Fact]
    public void RecurringErrors_GetTheirOwnSection()
    {
        var sections = Build(Analyze(
            EventSamples.At("SomeVendor", 5, 1, message: "It broke"),
            EventSamples.At("SomeVendor", 5, 2),
            EventSamples.At("SomeVendor", 5, 3)));

        Assert.Equal(2, sections.Count);
        Assert.Equal("Recurring errors", sections[1].Title);
        var row = Assert.Single(sections[1].Rows);
        Assert.Equal("SomeVendor (event 5)", row.Label);
        Assert.Contains("3 time(s)", row.Value, StringComparison.Ordinal);
        Assert.EndsWith(": It broke", row.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryTopicAndCause_HasTranslatedText()
    {
        var events = new List<LogEvent>
        {
            EventSamples.At("Microsoft-Windows-WER-SystemErrorReporting", 1001),
            EventSamples.At("Microsoft-Windows-Kernel-Power", 41),
            EventSamples.At("disk", 7),
            EventSamples.At("Microsoft-Windows-WHEA-Logger", 18),
            EventSamples.At("Microsoft-Windows-Kernel-PnP", 219),
            EventSamples.At("Display", 4101),
            EventSamples.At("Service Control Manager", 7034),
            EventSamples.At("Application Error", 1000),
            EventSamples.At("Microsoft-Windows-WindowsUpdateClient", 20),
        };
        foreach (var cause in Enum.GetValues<StopCause>())
        {
            var code = cause == StopCause.Unknown ? 0xABCDu : StopCodes.Find(StopCodesWith(cause))!.Code;
            events.Add(EventSamples.BlueScreen(StopCodes.Format(code)));
        }

        var diagnosis = Analyze([.. events]);
        var text = AllText(Build(diagnosis)).ToList();

        Assert.Equal(Enum.GetValues<EventTopic>().Length, diagnosis.Findings.Count);
        Assert.DoesNotContain(text, t => t.Contains("[Events.", StringComparison.Ordinal));
        Assert.DoesNotContain(text, t => string.IsNullOrWhiteSpace(t));
    }

    private static uint StopCodesWith(StopCause cause) =>
        new[] { 0xAu, 0x1Au, 0x24u, 0x116u, 0x124u, 0xEFu, 0x9Fu, 0xE2u }
            .First(code => StopCodes.Find(code)?.Cause == cause);

    [Fact]
    public void Dates_FollowTheCulture()
    {
        var diagnosis = Analyze(EventSamples.BlueScreen("0x000000d1", 1));

        var italian = new EventsViewBuilder(CultureInfo.GetCultureInfo("it-IT")).Build(diagnosis);
        var english = Build(diagnosis);

        Assert.NotEqual(
            Assert.Single(italian).Rows[1].Value,
            Assert.Single(english).Rows[1].Value);
    }
}
