using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.RestorePoints;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Tests.Repairs;

public sealed class RestorePointTests
{
    [Fact]
    public void Plan_IsASingleRestorePointChangeWithTheVetrinoName()
    {
        using var fixture = new RepairFixture();

        var change = Assert.Single(fixture.Planner.Plan(RepairId.RestorePoint).Changes);

        Assert.Equal(ChangeKind.CreateRestorePoint, change.Kind);
        Assert.Equal(Text.Get(TextKeys.RepairRestorePointName), change.Target);
    }

    [Fact]
    public void Apply_AsksWindowsOnceAndLogsTheNumber()
    {
        using var fixture = new RepairFixture();

        var report = fixture.Run(RepairId.RestorePoint, ExecutionMode.Apply);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Applied, result.Outcome);
        Assert.Contains("42", result.Detail, StringComparison.Ordinal);
        Assert.Single(fixture.RestorePoints.Requests);
        Assert.Empty(fixture.Executor.Calls);
    }

    [Fact]
    public void Simulation_DoesNotAskWindows()
    {
        using var fixture = new RepairFixture();

        var report = fixture.Run(RepairId.RestorePoint, ExecutionMode.Simulate);

        Assert.Equal(ChangeOutcome.Simulated, Assert.Single(report.Results).Outcome);
        Assert.Empty(fixture.RestorePoints.Requests);
    }

    [Fact]
    public void DecliningTheConfirmation_DoesNotAskWindows()
    {
        using var fixture = new RepairFixture();

        var report = fixture.Run(RepairId.RestorePoint, ExecutionMode.Apply, confirm: false);

        Assert.True(report.WasCancelled);
        Assert.Empty(fixture.RestorePoints.Requests);
    }

    [Fact]
    public void WithoutAdministratorRights_NothingIsRequested()
    {
        using var fixture = new RepairFixture(administrator: false);

        var report = fixture.Run(RepairId.RestorePoint, ExecutionMode.Apply);

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
        Assert.Empty(fixture.RestorePoints.Requests);
    }

    [Fact]
    public void OutsideWindows_NothingIsRequested()
    {
        using var fixture = new RepairFixture(windows: false);

        var report = fixture.Run(RepairId.RestorePoint, ExecutionMode.Apply);

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
        Assert.Empty(fixture.RestorePoints.Requests);
    }

    [Fact]
    public void WhenWindowsCreatesNothing_TheRunFailsWithTheReason()
    {
        using var fixture = new RepairFixture(restorePoints: new FakeRestorePoints { Problem = "one every 24 hours" });

        var report = fixture.Run(RepairId.RestorePoint, ExecutionMode.Apply);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Failed, result.Outcome);
        Assert.Equal("one every 24 hours", result.Detail);
    }

    [Fact]
    public void WithoutAService_TheDefaultNeverCreatesAnything()
    {
        var result = new UnavailableRestorePointService().Create("x");

        Assert.False(result.Created);
        Assert.False(string.IsNullOrWhiteSpace(result.Problem));
    }

    [Fact]
    public void TheRestorePointCreatesNoFileAndDeletesNothing()
    {
        using var fixture = new RepairFixture();
        fixture.Temp.CreateFile(@"UserTemp\keep.txt", "x");

        fixture.Run(RepairId.RestorePoint, ExecutionMode.Apply);

        Assert.True(File.Exists(fixture.Temp.Combine("UserTemp", "keep.txt")));
    }
}
