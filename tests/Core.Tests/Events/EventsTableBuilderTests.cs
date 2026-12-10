using System.Globalization;
using Vetrino.Core.Events;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Tests.Events;

public class EventsTableBuilderTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    private static EventDiagnosis Analyze(params LogEvent[] events) =>
        EventAnalyzer.Analyze(EventSamples.Read(events), EventSamples.Now, 30);

    [Fact]
    public void Tiles_AreOnePerTopic_EvenWhenNothingWasFound()
    {
        var tiles = new EventsTableBuilder(English).Tiles(Analyze());

        Assert.Equal(Enum.GetValues<EventTopic>().Length, tiles.Count);
        Assert.All(tiles, t => Assert.Equal(RowLevel.Good, t.Level));
        Assert.All(tiles, t => Assert.Equal("None found", t.Value));
    }

    [Fact]
    public void Tiles_MarkTheTopicsThatWereFound()
    {
        var tiles = new EventsTableBuilder(English).Tiles(Analyze(EventSamples.BlueScreen("0x000000d1", 2)));

        var blue = Assert.Single(tiles, t => t.Title == "Blue screens (system crashes)");
        Assert.Equal(RowLevel.Warning, blue.Level);
        Assert.Equal("1 time(s)", blue.Value);
        Assert.StartsWith("Last: ", blue.Detail, StringComparison.Ordinal);
        Assert.Equal(tiles.Count - 1, tiles.Count(t => t.Level == RowLevel.Good));
    }

    [Fact]
    public void Rows_ForABlueScreen_HaveTheStopCodeAndTheCause()
    {
        var rows = new EventsTableBuilder(English).Rows(Analyze(EventSamples.BlueScreen("0x000000d1", 2)));

        var row = Assert.Single(rows);
        Assert.Equal("Blue screens (system crashes)", row.Kind);
        Assert.Contains("0x000000D1", row.Name, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(row.Cause);
        Assert.NotEmpty(row.Explanation);
    }

    [Fact]
    public void Rows_WithNoFindings_AreEmpty()
    {
        Assert.Empty(new EventsTableBuilder(English).Rows(Analyze()));
    }
}
