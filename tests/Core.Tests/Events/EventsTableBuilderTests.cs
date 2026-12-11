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

    [Fact]
    public void Advice_ForABlueScreen_DependsOnTheCause()
    {
        var builder = new EventsTableBuilder(English);
        var row = Assert.Single(builder.Rows(Analyze(EventSamples.BlueScreen("0x0000001a", 1))));

        Assert.Equal(StopCause.Memory, row.CauseKind);
        var lines = builder.Advice(row);
        Assert.Contains("mdsched.exe", lines[0].Text, StringComparison.Ordinal);
        Assert.Equal(Enumerable.Range(1, lines.Count), lines.Select(l => l.Number));
    }

    [Fact]
    public void Advice_RecurringErrors_HaveNone()
    {
        var row = new EventTableRow("Repeating", "x", 3, EventSamples.Now, string.Empty, string.Empty);

        Assert.Empty(new EventsTableBuilder(English).Advice(row));
    }

    [Theory]
    [InlineData(EventTopic.BlueScreen, StopCause.Unknown)]
    [InlineData(EventTopic.BlueScreen, StopCause.Driver)]
    [InlineData(EventTopic.BlueScreen, StopCause.Disk)]
    [InlineData(EventTopic.BlueScreen, StopCause.SystemFiles)]
    [InlineData(EventTopic.Driver, StopCause.Unknown)]
    [InlineData(EventTopic.Service, StopCause.Unknown)]
    [InlineData(EventTopic.Application, StopCause.Unknown)]
    [InlineData(EventTopic.Update, StopCause.Unknown)]
    public void Advice_RunsTheComponentStoreCheckBeforeSystemFileChecker(EventTopic topic, StopCause cause)
    {
        var steps = EventAdvice.For(topic, cause).Select(i => i.Step).ToList();

        Assert.Contains(AdviceStep.SystemFiles, steps);
        Assert.True(steps.IndexOf(AdviceStep.ComponentStore) is >= 0 && steps.IndexOf(AdviceStep.ComponentStore) < steps.IndexOf(AdviceStep.SystemFiles));
    }

    [Fact]
    public void Advice_CreatesTheRestorePointBeforeTheRepairs()
    {
        foreach (var topic in Enum.GetValues<EventTopic>())
        {
            var steps = EventAdvice.For(topic).Select(i => i.Step).ToList();
            var restore = steps.IndexOf(AdviceStep.RestorePoint);
            if (restore >= 0)
            {
                Assert.True(steps.IndexOf(AdviceStep.ComponentStore) < 0 || restore < steps.IndexOf(AdviceStep.ComponentStore));
            }
        }
    }

    [Fact]
    public void Advice_EveryTopicHasStepsAndEveryStepHasText()
    {
        var builder = new EventsTableBuilder(English);
        foreach (var topic in Enum.GetValues<EventTopic>())
        {
            var row = new EventTableRow("k", "n", 1, EventSamples.Now, string.Empty, string.Empty, topic);
            var lines = builder.Advice(row);
            Assert.NotEmpty(lines);
            Assert.All(lines, l => Assert.False(string.IsNullOrWhiteSpace(l.Text)));
        }
    }

    [Fact]
    public void Advice_AManuallyStartedCrash_NeedsNoRepair()
    {
        Assert.Empty(EventAdvice.For(EventTopic.BlueScreen, StopCause.Manual));
    }

    [Fact]
    public void Seen_HasTheCountTheLastTimeAndTheCause()
    {
        var builder = new EventsTableBuilder(English);
        var row = Assert.Single(builder.Rows(Analyze(EventSamples.BlueScreen("0x000000d1", 2))));

        var seen = builder.Seen(row);

        Assert.StartsWith("1 time(s), last ", seen, StringComparison.Ordinal);
        Assert.Contains("Likely cause: ", seen, StringComparison.Ordinal);
    }

    [Fact]
    public void Detail_ForABlueScreen_HasTheTitleTheCountTheCauseAndTheExplanationApart()
    {
        var builder = new EventsTableBuilder(English);
        var row = Assert.Single(builder.Rows(Analyze(EventSamples.BlueScreen("0x000000d1", 2))));

        var detail = builder.Detail(row);

        Assert.StartsWith("Blue screens (system crashes): 0x000000D1", detail.Title, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("1 time(s), last ", detail.Seen, StringComparison.Ordinal);
        Assert.DoesNotContain("Likely cause", detail.Seen, StringComparison.Ordinal);
        Assert.StartsWith("Likely cause: ", detail.Cause, StringComparison.Ordinal);
        Assert.Equal(row.Explanation, detail.Explanation);
        Assert.Equal(detail.Seen + " · " + detail.Cause, builder.Seen(row));
    }

    [Fact]
    public void Detail_WithoutAKnownCause_HasNoCauseLine()
    {
        var builder = new EventsTableBuilder(English);
        var row = new EventTableRow("Drivers that failed to load", "Kernel-PnP (219)", 8, EventSamples.Now, string.Empty, "Windows could not load a driver.", EventTopic.Driver);

        var detail = builder.Detail(row);

        Assert.Equal(string.Empty, detail.Cause);
        Assert.Equal("Drivers that failed to load: Kernel-PnP (219)", detail.Title);
        Assert.Equal(detail.Seen, builder.Seen(row));
    }

    [Fact]
    public void SelectedIndex_OfAnEmptyTable_IsNone()
    {
        Assert.Equal(-1, new EventsTableBuilder(English).SelectedIndex([], null));
    }

    [Fact]
    public void SelectedIndex_WithNothingSelectedYet_IsTheFirstLine()
    {
        var rows = Rows(3);

        Assert.Equal(0, new EventsTableBuilder(English).SelectedIndex(rows, null));
    }

    [Fact]
    public void SelectedIndex_KeepsTheSelectedLineWhenTheTableChanges()
    {
        var rows = Rows(4);

        // The filter removed the first line: the same problem is now at the top, and it stays selected.
        Assert.Equal(0, new EventsTableBuilder(English).SelectedIndex(rows.Skip(2).ToList(), rows[2]));
        Assert.Equal(3, new EventsTableBuilder(English).SelectedIndex(rows, rows[3]));
    }

    [Fact]
    public void SelectedIndex_FallsBackToTheFirstLineWhenTheSelectedOneIsGone()
    {
        var rows = Rows(4);

        Assert.Equal(0, new EventsTableBuilder(English).SelectedIndex(rows.Take(2).ToList(), rows[3]));
    }

    private static List<EventTableRow> Rows(int count) =>
        Enumerable.Range(1, count)
            .Select(i => new EventTableRow("Kind", $"Name {i}", i, EventSamples.Now, string.Empty, string.Empty, EventTopic.Driver))
            .ToList();

    [Fact]
    public void CopyText_HasTheProblemTheExplanationAndTheNumberedSteps()
    {
        var builder = new EventsTableBuilder(English);
        var row = new EventTableRow("Drivers that failed to load", "Kernel-PnP (219)", 8, EventSamples.Now, string.Empty, "Windows could not load a driver.", EventTopic.Driver);

        var text = builder.CopyText(row);

        Assert.StartsWith("Drivers that failed to load: Kernel-PnP (219)", text, StringComparison.Ordinal);
        Assert.Contains("Windows could not load a driver.", text, StringComparison.Ordinal);
        Assert.Contains("What to do", text, StringComparison.Ordinal);
        Assert.Contains("1. Create a restore point", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Likely cause", text, StringComparison.Ordinal);
    }

    [Fact]
    public void CopyText_ForARepeatingError_HasNoSteps()
    {
        var row = new EventTableRow("Repeating error", "SideBySide (event 33)", 14, EventSamples.Now, string.Empty, "Activation context failed.");

        Assert.DoesNotContain("What to do", new EventsTableBuilder(English).CopyText(row), StringComparison.Ordinal);
    }

    [Fact]
    public void Filters_StartWithAll_AndListOnlyTheKindsFound()
    {
        var diagnosis = Analyze(EventSamples.BlueScreen("0x000000d1", 2));

        var filters = new EventsTableBuilder(English).Filters(diagnosis);

        Assert.True(filters[0].IsAll);
        Assert.Equal("All", filters[0].Label);
        var blue = Assert.Single(filters, f => f.Topic == EventTopic.BlueScreen);
        Assert.Equal("Blue screens (system crashes) (1)", blue.Label);
        Assert.Equal(2, filters.Count);
    }

    [Fact]
    public void NothingFound_ListsTheKindsWithoutFindings()
    {
        var text = new EventsTableBuilder(English).NothingFound(Analyze(EventSamples.BlueScreen("0x000000d1", 2)));

        Assert.StartsWith("Nothing found for: ", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Blue screens", text, StringComparison.Ordinal);
    }

    [Fact]
    public void FilterMatches_ByKindAndText()
    {
        var blue = new EventTableRow("Blue screens", "0x0A IRQL", 1, EventSamples.Now, "a driver", "x", EventTopic.BlueScreen);
        var recurring = new EventTableRow("Repeating error", "SideBySide (event 33)", 14, EventSamples.Now, string.Empty, "x");
        var all = new EventFilterChoice(null, false, "All");
        var onlyBlue = new EventFilterChoice(EventTopic.BlueScreen, false, "Blue");
        var onlyRecurring = new EventFilterChoice(null, true, "Repeating");

        Assert.True(all.Matches(blue, string.Empty));
        Assert.True(all.Matches(recurring, "sidebyside"));
        Assert.False(all.Matches(recurring, "irql"));
        Assert.True(onlyBlue.Matches(blue, "DRIVER"));
        Assert.False(onlyBlue.Matches(recurring, string.Empty));
        Assert.True(onlyRecurring.Matches(recurring, string.Empty));
        Assert.False(onlyRecurring.Matches(blue, string.Empty));
    }
}
