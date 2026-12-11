using System.Globalization;
using Vetrino.Core.Overview;
using Vetrino.Core.Updates;

namespace Vetrino.Core.Tests.Updates;

public class UpdatesViewBuilderTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static IReadOnlyList<ViewSection> Build(UpdateSnapshot snapshot) => new UpdatesViewBuilder(English).Build(snapshot);

    private static ViewRow Row(IReadOnlyList<ViewSection> sections, string section, string label) =>
        sections.Single(s => s.Title == section).Rows.Single(r => r.Label == label);

    private static UpdateHistoryEntry Entry(string title, UpdateResult result, int code = 0, UpdateOperation op = UpdateOperation.Install, int day = 1) =>
        new(new DateTimeOffset(2026, 1, day, 12, 0, 0, TimeSpan.Zero), title, op, result, code);

    [Fact]
    public void Build_ReturnsSummaryPendingAndHistory()
    {
        var sections = Build(new UpdateSnapshot([], null, [], null, false));

        Assert.Equal(["Summary", "Waiting to install", "History"], sections.Select(s => s.Title));
    }

    [Fact]
    public void Summary_NothingWaiting_IsGood()
    {
        var sections = Build(new UpdateSnapshot([], null, [], null, false));

        Assert.Equal(RowLevel.Good, Row(sections, "Summary", "Updates waiting").Level);
        Assert.Equal(RowLevel.Good, Row(sections, "Summary", "Restart pending").Level);
        Assert.Equal("Nothing in the history shown", Row(sections, "Summary", "Last successful install").Value);
        Assert.Equal(RowLevel.Good, Row(sections, "Waiting to install", "No updates are waiting.").Level);
        Assert.Single(sections[2].Rows);
    }

    [Fact]
    public void Summary_PendingAndRestart_AreWarnings()
    {
        var pending = new PendingUpdate("Security Update", ["5034441", "5034442"], 150L * 1024 * 1024, "Security Updates", false, true);
        var sections = Build(new UpdateSnapshot([pending], null, [], null, true));

        var waiting = Row(sections, "Summary", "Updates waiting");
        Assert.Equal("1", waiting.Value);
        Assert.Equal(RowLevel.Warning, waiting.Level);
        Assert.Equal(RowLevel.Warning, Row(sections, "Summary", "Restart pending").Level);

        var row = Assert.Single(sections[1].Rows);
        Assert.Equal("Security Update", row.Label);
        Assert.Equal("KB5034441, KB5034442 · Security Updates · 150 MB · restart may be needed", row.Value);
    }

    [Fact]
    public void Pending_DriverUpdate_IsMarked()
    {
        var driver = new PendingUpdate("Some driver", [], 0, string.Empty, true, false);

        var row = Assert.Single(Build(new UpdateSnapshot([driver], null, [], null, null))[1].Rows);

        Assert.Equal("driver", row.Value);
    }

    [Fact]
    public void FirstLook_ShowsTheHistoryAndSaysTheSearchIsRunning()
    {
        var history = new[] { Entry("Older update", UpdateResult.Succeeded, day: 3) };
        var sections = Build(new UpdateSnapshot(null, null, history, null, false, Searching: true));

        var waiting = Row(sections, "Summary", "Updates waiting");
        Assert.Equal("Searching Windows Update...", waiting.Value);
        Assert.Equal(RowLevel.Normal, waiting.Level);
        var pending = Assert.Single(sections[1].Rows);
        Assert.Equal("Searching Windows Update...", pending.Label);
        Assert.Equal(RowLevel.Normal, pending.Level);
        Assert.NotEmpty(Row(sections, "Summary", "Last successful install").Value);
        Assert.Equal("Older update", Assert.Single(sections[2].Rows).Label);
    }

    [Fact]
    public void FirstLook_IsNotShownAsAWarning_UnlikeASearchThatFailed()
    {
        var searching = Build(new UpdateSnapshot(null, null, [], null, null, Searching: true));
        var failed = Build(new UpdateSnapshot(null, "No network.", [], null, null));

        Assert.DoesNotContain(searching.SelectMany(s => s.Rows), r => r.Level == RowLevel.Warning);
        Assert.Contains(failed.SelectMany(s => s.Rows), r => r.Level == RowLevel.Warning);
    }

    [Fact]
    public void Summary_FailedSearch_SaysNotChecked_AndShowsTheReason()
    {
        var sections = Build(new UpdateSnapshot(null, "Could not search for updates: 0x8024402C", [], null, null));

        Assert.Equal("Could not be checked", Row(sections, "Summary", "Updates waiting").Value);
        var problem = Assert.Single(sections[1].Rows);
        Assert.Equal(RowLevel.Warning, problem.Level);
        Assert.Contains("0x8024402C", problem.Label, StringComparison.Ordinal);
        Assert.DoesNotContain(sections[0].Rows, r => r.Label == "Restart pending");
    }

    [Fact]
    public void History_FailedEntry_ShowsCodeAndMeaning_AsWarning()
    {
        var history = new[]
        {
            Entry("Good update", UpdateResult.Succeeded, day: 2),
            Entry("Bad update", UpdateResult.Failed, unchecked((int)0x80070422), day: 3),
        };

        var sections = Build(new UpdateSnapshot([], null, history, null, null));

        var bad = sections[2].Rows.Single(r => r.Label == "Bad update");
        Assert.Equal(RowLevel.Warning, bad.Level);
        Assert.Contains("failed", bad.Value, StringComparison.Ordinal);
        Assert.Contains("0x80070422: The Windows Update service is stopped or disabled.", bad.Value, StringComparison.Ordinal);
        Assert.Equal(RowLevel.Good, sections[2].Rows.Single(r => r.Label == "Good update").Level);
        Assert.Equal("1", Row(sections, "Summary", "Failed in the history shown").Value);
        Assert.Contains(sections[0].Rows, r => r.Label.Contains("Repairs page", StringComparison.Ordinal));
    }

    [Fact]
    public void History_IsNewestFirst_AndLastInstallIgnoresRemovalsAndFailures()
    {
        var history = new[]
        {
            Entry("A", UpdateResult.Succeeded, day: 5),
            Entry("B", UpdateResult.Failed, day: 9),
            Entry("C", UpdateResult.Succeeded, op: UpdateOperation.Uninstall, day: 12),
            Entry("D", UpdateResult.Succeeded, day: 3),
        };

        var sections = Build(new UpdateSnapshot([], null, history, null, null));

        Assert.Equal(["C", "B", "A", "D"], sections[2].Rows.Select(r => r.Label));
        Assert.Contains("Removal", sections[2].Rows[0].Value, StringComparison.Ordinal);
        Assert.Contains("1/5/2026", Row(sections, "Summary", "Last successful install").Value, StringComparison.Ordinal);
    }

    [Fact]
    public void History_SuccessWithAStaleCode_DoesNotShowTheCode()
    {
        var sections = Build(new UpdateSnapshot([], null, [Entry("A", UpdateResult.Succeeded, unchecked((int)0x80070422))], null, null));

        Assert.DoesNotContain("0x", sections[2].Rows[0].Value, StringComparison.Ordinal);
    }

    [Fact]
    public void History_EmptyTitle_UsesAPlaceholder_AndProblemIsShown()
    {
        var sections = Build(new UpdateSnapshot([], null, [Entry(" ", UpdateResult.SucceededWithErrors)], null, null));
        Assert.Equal("(no title)", sections[2].Rows[0].Label);
        Assert.Contains("finished with errors", sections[2].Rows[0].Value, StringComparison.Ordinal);

        var failed = Build(new UpdateSnapshot([], null, null, "Could not read the history: x", null));
        Assert.Equal(RowLevel.Warning, Assert.Single(failed[2].Rows).Level);
    }
}
