using System.Globalization;
using Vetrino.Core.Overview;
using Vetrino.Core.Overview.Report;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;
using Vetrino.Core.Tests.Overview;
using Vetrino.Core.Tests.Safety;

namespace Vetrino.Core.Tests.Repairs;

public sealed class RepairsReportTests : IDisposable
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 20, 30, 0, TimeSpan.Zero);

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static RunReport Run(ExecutionMode mode, params ChangeResult[] results) => new("Reset the network stack", mode, results);

    private static ChangeResult Result(ChangeOutcome outcome, string? detail = null) =>
        new(ChangeKind.RunCommand, "netsh.exe winsock reset", outcome, detail);

    [Fact]
    public void Builder_MakesOneSectionPerRunAndMarksTheOutcomes()
    {
        var sections = new RepairsViewBuilder(English).Build(
        [
            Run(ExecutionMode.Apply, Result(ChangeOutcome.Applied, "Finished"), Result(ChangeOutcome.Failed, "Access denied"), Result(ChangeOutcome.Cancelled)),
            Run(ExecutionMode.Simulate, Result(ChangeOutcome.Simulated)),
        ]);

        Assert.Equal(["Reset the network stack", "Reset the network stack (simulation)"], sections.Select(s => s.Title));
        Assert.Equal([RowLevel.Good, RowLevel.Warning, RowLevel.Normal], sections[0].Rows.Select(r => r.Level));
        Assert.Equal("Run command: netsh.exe winsock reset", sections[0].Rows[0].Label);
        Assert.Contains("Access denied", sections[0].Rows[1].Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Builder_SaysWhenThereWasNothingToDo()
    {
        var section = Assert.Single(new RepairsViewBuilder(English).Build([Run(ExecutionMode.Apply)]));

        Assert.Equal("There is nothing to do.", Assert.Single(section.Rows).Value);
    }

    [Fact]
    public void Report_ListsTheActionsAfterTheOtherSections()
    {
        var overview = OverviewCollector.Collect(new SampleSource());

        var html = HtmlReport.Render(overview, English, null, [Run(ExecutionMode.Apply, Result(ChangeOutcome.Failed, "Access denied <b>"))]);

        Assert.Contains(">Reset the network stack</h2>", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf(">Security</h2>", StringComparison.Ordinal) < html.IndexOf(">Reset the network stack</h2>", StringComparison.Ordinal));
        Assert.Contains("Access denied &lt;b&gt;", html, StringComparison.Ordinal);
        Assert.Contains("<strong>Reset the network stack</strong> – Run command: netsh.exe winsock reset", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Report_WithoutActionsHasNoRepairSection()
    {
        var overview = OverviewCollector.Collect(new SampleSource());

        Assert.DoesNotContain("Reset the network stack", HtmlReport.Render(overview, English, null, []), StringComparison.Ordinal);
    }

    [Fact]
    public void History_GroupsEntriesByRunInOrder()
    {
        ActionLogEntry Entry(string run, string action, string target, ChangeOutcome outcome) =>
            new(Now, run, action, ExecutionMode.Apply, ChangeKind.RunCommand, target, outcome, null);

        var runs = ActionHistory.ToRuns(
        [
            Entry("a", "First", "x", ChangeOutcome.Applied),
            Entry("a", "First", "y", ChangeOutcome.Failed),
            Entry("b", "Second", "z", ChangeOutcome.Applied),
        ]);

        Assert.Equal(["First", "Second"], runs.Select(r => r.Title));
        Assert.Equal(2, runs[0].Results.Count);
        Assert.True(runs[0].HasFailures);
    }

    [Fact]
    public void History_LoadReadsTheLogFilesOfTheLastDays()
    {
        var log = new JsonLinesActionLog(_temp.Combine("Logs"));
        void Write(DateTimeOffset time, string run) =>
            log.Write(new ActionLogEntry(time, run, "Action " + run, ExecutionMode.Apply, ChangeKind.RunCommand, "cmd", ChangeOutcome.Applied, null));

        Write(Now.AddDays(-5), "old");
        Write(Now.AddDays(-1), "yesterday");
        Write(Now, "today");

        var runs = ActionHistory.Load(log, 2, Now);

        Assert.Equal(["Action yesterday", "Action today"], runs.Select(r => r.Title));
    }

    [Fact]
    public void History_LoadWithNoLogIsEmpty()
    {
        Assert.Empty(ActionHistory.Load(new JsonLinesActionLog(_temp.Combine("None")), 7, Now));
    }
}
