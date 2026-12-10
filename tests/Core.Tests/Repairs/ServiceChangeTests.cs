using System.ComponentModel;
using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Services;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Tests.Repairs;

public class ServiceChangeTests
{
    private static ChangeResult Result(RunReport report, ChangeKind kind, string service) =>
        Assert.Single(report.Results, r => r.Kind == kind && r.Target == service);

    [Fact]
    public void ARunningServiceIsStoppedAndStartedAgain()
    {
        using var fixture = new RepairFixture();

        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Apply);

        Assert.Equal("Stopped.", Result(report, ChangeKind.StopService, "bits").Detail);
        Assert.Equal("Started.", Result(report, ChangeKind.StartService, "bits").Detail);
        Assert.Equal(
            ["stop wuauserv", "stop cryptSvc", "stop bits", "stop msiserver", "start wuauserv", "start cryptSvc", "start bits", "start msiserver"],
            fixture.Services.Calls);
    }

    [Fact]
    public void ADisabledServiceIsNotStarted_AndTheListSaysWhy()
    {
        var services = new FakeServices();
        services.Services["wuauserv"] = new ServiceStatus(ServiceState.Stopped, IsDisabled: true);
        using var fixture = new RepairFixture(services: services);

        var preview = fixture.Planner.Plan(RepairId.WindowsUpdate).Preview();
        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Apply);

        var start = Result(report, ChangeKind.StartService, "wuauserv");
        Assert.Equal(ChangeOutcome.Blocked, start.Outcome);
        Assert.Contains("disabled", start.Detail, StringComparison.Ordinal);
        Assert.Contains(preview, p => p.Change.Kind == ChangeKind.StartService && p.Check.SkipOutcome == ChangeOutcome.Blocked);
        Assert.DoesNotContain("start wuauserv", services.Calls);
    }

    [Fact]
    public void AMissingServiceIsNotFound()
    {
        var services = new FakeServices();
        services.Services.Remove("msiserver");
        using var fixture = new RepairFixture(services: services);

        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Apply);

        Assert.Equal(ChangeOutcome.NotFound, Result(report, ChangeKind.StopService, "msiserver").Outcome);
        Assert.Equal(ChangeOutcome.NotFound, Result(report, ChangeKind.StartService, "msiserver").Outcome);
        Assert.False(report.HasFailures);
    }

    [Fact]
    public void ARefusal_IsAFailureWithTheReasonWindowsGave()
    {
        var denied = new Win32Exception(5);
        var services = new FakeServices { Failure = call => call == "stop bits" ? new InvalidOperationException("Cannot stop bits.", denied) : null };
        using var fixture = new RepairFixture(services: services);

        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Apply);

        var stop = Result(report, ChangeKind.StopService, "bits");
        Assert.Equal(ChangeOutcome.Failed, stop.Outcome);
        Assert.Contains("bits", stop.Detail, StringComparison.Ordinal);
        Assert.Contains(denied.Message, stop.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void ATimeout_SaysHowLongItWaited()
    {
        var services = new FakeServices { Failure = call => call == "stop wuauserv" ? new TimeoutException() : null };
        using var fixture = new RepairFixture(services: services);

        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Apply);

        var stop = Result(report, ChangeKind.StopService, "wuauserv");
        Assert.Equal(ChangeOutcome.Failed, stop.Outcome);
        Assert.Contains("120 seconds", stop.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutAdministratorRights_NoServiceIsTouched()
    {
        using var fixture = new RepairFixture(administrator: false);

        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Apply);

        Assert.All(report.Results, r => Assert.Equal(ChangeOutcome.Blocked, r.Outcome));
        Assert.Empty(fixture.Services.Calls);
    }

    [Fact]
    public void Simulation_TouchesNoService()
    {
        using var fixture = new RepairFixture();

        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Simulate);

        Assert.All(report.Results.Where(r => r.Kind is ChangeKind.StopService or ChangeKind.StartService), r => Assert.Equal(ChangeOutcome.Simulated, r.Outcome));
        Assert.Empty(fixture.Services.Calls);
    }

    [Fact]
    public void EveryServiceKind_HasAName()
    {
        Assert.Equal("Stop service", SafetyText.Describe(ChangeKind.StopService));
        Assert.Equal("Start service", SafetyText.Describe(ChangeKind.StartService));
    }
}
