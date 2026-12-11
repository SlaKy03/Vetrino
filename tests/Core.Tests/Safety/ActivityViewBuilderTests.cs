using System.Globalization;
using Vetrino.Core.Overview;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;

namespace Vetrino.Core.Tests.Safety;

public sealed class ActivityViewBuilderTests : IDisposable
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 20, 30, 0, TimeSpan.Zero);

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static ActionLogEntry Entry(
        DateTimeOffset time, string run, string action, ChangeOutcome outcome = ChangeOutcome.Applied, ExecutionMode mode = ExecutionMode.Apply) =>
        new(time, run, action, mode, ChangeKind.RunCommand, "cmd " + run, outcome, null);

    [Fact]
    public void NoEntries_NoSections()
    {
        Assert.Empty(new ActivityViewBuilder(English).Build([]));
    }

    [Fact]
    public void OneSectionPerRun_NewestFirst()
    {
        var sections = new ActivityViewBuilder(English).Build(
        [
            Entry(Now.AddHours(-3), "old", "Old action"),
            Entry(Now.AddHours(-3), "old", "Old action"),
            Entry(Now, "new", "New action"),
        ]);

        Assert.Equal(2, sections.Count);
        Assert.EndsWith("New action", sections[0].Title, StringComparison.Ordinal);
        Assert.EndsWith("Old action", sections[1].Title, StringComparison.Ordinal);
        Assert.Equal(2, sections[1].Rows.Count);
    }

    [Fact]
    public void TheTitleStartsWithTheLocalStartTimeOfTheRun()
    {
        var section = Assert.Single(new ActivityViewBuilder(English).Build([Entry(Now, "a", "Reset the network")]));

        Assert.Equal($"{Now.ToLocalTime().ToString("g", English)} – Reset the network", section.Title);
    }

    [Fact]
    public void TwoRunsOfTheSameAction_HaveDifferentTitles()
    {
        var sections = new ActivityViewBuilder(English).Build([Entry(Now.AddHours(-2), "a", "Clean"), Entry(Now, "b", "Clean")]);

        Assert.NotEqual(sections[0].Title, sections[1].Title);
    }

    [Fact]
    public void ASimulatedRun_IsMarkedAndFailuresNeedAttention()
    {
        var sections = new ActivityViewBuilder(English).Build(
        [
            Entry(Now, "sim", "Clean", ChangeOutcome.Simulated, ExecutionMode.Simulate),
            Entry(Now.AddHours(-1), "bad", "Reset", ChangeOutcome.Failed),
        ]);

        Assert.EndsWith("Clean (simulation)", sections[0].Title, StringComparison.Ordinal);
        Assert.Equal(RowLevel.Warning, Assert.Single(sections[1].Rows).Level);
    }

    [Fact]
    public void ARunSaysWhoRanItOnWhichPc()
    {
        var entry = Entry(Now, "a", "Clean") with { User = @"CORP\tech", Computer = "PC-042", Version = "0.2.1" };

        var section = Assert.Single(new ActivityViewBuilder(English).Build([entry, entry]));

        var last = section.Rows[^1];
        Assert.Equal(3, section.Rows.Count);
        Assert.True(last.IsDetail);
        Assert.Equal("Run by", last.Label);
        Assert.Equal(@"CORP\tech on PC-042, Vetrino 0.2.1", last.Value);
    }

    [Fact]
    public void ARunFromBeforeTheStamp_HasNoRunByRow()
    {
        var section = Assert.Single(new ActivityViewBuilder(English).Build([Entry(Now, "a", "Clean")]));

        Assert.DoesNotContain(section.Rows, r => r.Label == "Run by");
    }

    private static ActionLogEntry Change(
        string run, string action, ChangeKind kind, string target, ChangeOutcome outcome = ChangeOutcome.Applied, string? detail = null) =>
        new(Now, run, action, ExecutionMode.Apply, kind, target, outcome, detail);

    [Theory]
    [InlineData(new[] { ChangeKind.DeleteFile, ChangeKind.DeleteFolder }, ActivityCategory.Cleanup)]
    [InlineData(new[] { ChangeKind.StopService, ChangeKind.DeleteFile, ChangeKind.StartService }, ActivityCategory.Cleanup)]
    [InlineData(new[] { ChangeKind.EmptyRecycleBin }, ActivityCategory.Cleanup)]
    [InlineData(new[] { ChangeKind.StopService, ChangeKind.RenameFolder, ChangeKind.StartService }, ActivityCategory.Repairs)]
    [InlineData(new[] { ChangeKind.CreateRestorePoint, ChangeKind.RunCommand }, ActivityCategory.Repairs)]
    [InlineData(new[] { ChangeKind.PurgePrintQueue }, ActivityCategory.Repairs)]
    [InlineData(new[] { ChangeKind.SaveNetworkSettings, ChangeKind.RunCommand }, ActivityCategory.Repairs)]
    [InlineData(new[] { ChangeKind.DisableStartupItem }, ActivityCategory.Startup)]
    [InlineData(new[] { ChangeKind.EnableStartupItem }, ActivityCategory.Startup)]
    [InlineData(new[] { ChangeKind.CreateRestorePoint, ChangeKind.UninstallProgram }, ActivityCategory.Programs)]
    public void Category_FollowsTheKindsOfChange(ChangeKind[] kinds, ActivityCategory expected)
    {
        Assert.Equal(expected, ActivityCategories.Of(kinds));
    }

    [Fact]
    public void TheEmptyFilter_ShowsEverything()
    {
        Assert.True(ActivityFilter.None.IsEmpty);
        Assert.True(new ActivityFilter(Search: "  ").IsEmpty);
        Assert.False(new ActivityFilter(OnlyProblems: true).IsEmpty);
    }

    [Fact]
    public void Category_KeepsOnlyTheRunsOfThatPart()
    {
        var entries = new[]
        {
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Temp\a.tmp"),
            Change("net", "Reset the network", ChangeKind.RunCommand, "ipconfig.exe /flushdns"),
            Change("start", "Turn off", ChangeKind.DisableStartupItem, "Updater"),
        };

        var sections = new ActivityViewBuilder(English).Build(entries, new ActivityFilter(ActivityCategory.Repairs));

        Assert.EndsWith("Reset the network", Assert.Single(sections).Title, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyProblems_KeepsTheFailedAndRefusedChanges_AndDropsRunsWithoutThem()
    {
        var entries = new[]
        {
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Temp\a.tmp"),
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Temp\locked.tmp", ChangeOutcome.Failed, "In use"),
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Windows\x.dll", ChangeOutcome.Blocked),
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Temp\gone.tmp", ChangeOutcome.NotFound),
            Change("ok", "Reset the network", ChangeKind.RunCommand, "ipconfig.exe /flushdns"),
        };

        var section = Assert.Single(new ActivityViewBuilder(English).Build(entries, new ActivityFilter(OnlyProblems: true)));

        Assert.Equal(2, section.Rows.Count);
        Assert.All(section.Rows, r => Assert.Equal(RowLevel.Warning, r.Level));
    }

    [Fact]
    public void Search_KeepsTheMatchingChanges_IgnoringCase()
    {
        var entries = new[]
        {
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Temp\Chrome\cache.tmp"),
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Temp\other.tmp"),
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Temp\x.tmp", ChangeOutcome.Failed, "Used by chrome.exe"),
            Change("net", "Reset the network", ChangeKind.RunCommand, "ipconfig.exe /flushdns"),
        };

        var section = Assert.Single(new ActivityViewBuilder(English).Build(entries, new ActivityFilter(Search: " CHROME ")));

        Assert.Equal(2, section.Rows.Count);
    }

    [Fact]
    public void Search_MatchingTheRunTitle_KeepsTheWholeRun()
    {
        var entries = new[]
        {
            Change("net", "Reset the network", ChangeKind.RunCommand, "ipconfig.exe /flushdns"),
            Change("net", "Reset the network", ChangeKind.RunCommand, "netsh.exe winsock reset"),
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Temp\a.tmp"),
        };

        var section = Assert.Single(new ActivityViewBuilder(English).Build(entries, new ActivityFilter(Search: "network")));

        Assert.Equal(2, section.Rows.Count);
    }

    [Fact]
    public void Filters_AddUp()
    {
        var entries = new[]
        {
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Temp\chrome.tmp", ChangeOutcome.Failed, "In use"),
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Temp\edge.tmp", ChangeOutcome.Failed, "In use"),
            Change("clean", "Clean up", ChangeKind.DeleteFile, @"C:\Temp\chrome2.tmp"),
            Change("net", "Reset the network", ChangeKind.RunCommand, "chrome", ChangeOutcome.Failed),
        };

        var filter = new ActivityFilter(ActivityCategory.Cleanup, OnlyProblems: true, Search: "chrome");
        var section = Assert.Single(new ActivityViewBuilder(English).Build(entries, filter));

        Assert.Contains("chrome.tmp", Assert.Single(section.Rows).Label, StringComparison.Ordinal);
    }

    [Fact]
    public void CountRuns_CountsEachRunOnce()
    {
        Assert.Equal(2, ActivityViewBuilder.CountRuns([Entry(Now, "a", "A"), Entry(Now, "a", "A"), Entry(Now, "b", "B")]));
    }

    [Fact]
    public void LoadEntries_ReadsTheLastDaysOldestFirst()
    {
        var log = new JsonLinesActionLog(_temp.Combine("Logs"));
        log.Write(Entry(Now.AddDays(-5), "old", "Old"));
        log.Write(Entry(Now, "today", "Today"));
        log.Write(Entry(Now.AddDays(-1), "yesterday", "Yesterday"));

        var entries = ActionHistory.LoadEntries(log, 2, Now);

        Assert.Equal(["yesterday", "today"], entries.Select(e => e.RunId));
    }
}
