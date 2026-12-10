using System.Runtime.InteropServices;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;
using Vetrino.Core.Startup;
using Vetrino.Core.Tests.Safety;

namespace Vetrino.Core.Tests.Startup;

public class StartupChangeTests
{
    private readonly FakeStartupStore _store = new();
    private readonly MemoryActionLog _log = new();

    private StartupPlanner Planner(bool administrator = true, bool windows = true) =>
        new(_store, new RepairEnvironment { IsWindows = windows, IsAdministrator = administrator });

    private RunReport Run(StartupPlanner planner, bool enable, ExecutionMode mode, bool answer, params StartupEntry[] entries) =>
        new ActionRunner(_log, new FakePrompt(answer)).Run(planner.Plan(entries, enable), mode);

    [Fact]
    public void Disable_TurnsTheItemOffAndSaysNothingWasDeleted()
    {
        var item = _store.Add("Tool");

        var report = Run(Planner(), enable: false, ExecutionMode.Apply, answer: true, item);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Applied, result.Outcome);
        Assert.Equal(ChangeKind.DisableStartupItem, result.Kind);
        Assert.Equal(Text.Get(TextKeys.StartupDetailDisabled), result.Detail);
        Assert.Equal(["off run:HKCU:Tool"], _store.Changes);
        Assert.False(_store.ReadStatus(item)!.Value.IsEnabled);
    }

    [Fact]
    public void Enable_TurnsADisabledItemBackOn()
    {
        var item = _store.Add("Tool", enabled: false);

        var report = Run(Planner(), enable: true, ExecutionMode.Apply, answer: true, item);

        Assert.Equal(ChangeOutcome.Applied, Assert.Single(report.Results).Outcome);
        Assert.Equal(ChangeKind.EnableStartupItem, report.Results[0].Kind);
        Assert.True(_store.ReadStatus(item)!.Value.IsEnabled);
    }

    [Fact]
    public void Simulation_ChangesNothing()
    {
        var item = _store.Add("Tool");

        var report = Run(Planner(), enable: false, ExecutionMode.Simulate, answer: true, item);

        Assert.Equal(ChangeOutcome.Simulated, Assert.Single(report.Results).Outcome);
        Assert.Empty(_store.Changes);
    }

    [Fact]
    public void Declined_ChangesNothing()
    {
        var item = _store.Add("Tool");

        var report = Run(Planner(), enable: false, ExecutionMode.Apply, answer: false, item);

        Assert.Equal(ChangeOutcome.Cancelled, Assert.Single(report.Results).Outcome);
        Assert.Empty(_store.Changes);
    }

    [Fact]
    public void WindowsSecurity_IsNeverTurnedOff()
    {
        var item = _store.Add("SecurityHealth", machineWide: true, command: @"%windir%\system32\SecurityHealthSystray.exe");

        var report = Run(Planner(), enable: false, ExecutionMode.Apply, answer: true, item);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Blocked, result.Outcome);
        Assert.Equal(Text.Get(TextKeys.StartupReasonProtected), result.Detail);
        Assert.Empty(_store.Changes);
    }

    [Fact]
    public void ALockedItem_IsLeftAsItIs()
    {
        var item = _store.Add("Managed", locked: true);

        var report = Run(Planner(), enable: false, ExecutionMode.Apply, answer: true, item);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Blocked, result.Outcome);
        Assert.Equal(Text.Get(TextKeys.StartupReasonLocked), result.Detail);
        Assert.Empty(_store.Changes);
    }

    [Fact]
    public void AnItemLockedAfterItWasListed_IsLeftAsItIs()
    {
        var item = _store.Add("Tool");
        _store.SetState(item, enabled: true, locked: true);

        var report = Run(Planner(), enable: false, ExecutionMode.Apply, answer: true, item);

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
        Assert.Empty(_store.Changes);
    }

    [Theory]
    [InlineData(StartupKind.RunKey, true)]
    [InlineData(StartupKind.RunKey32, true)]
    [InlineData(StartupKind.StartupFolder, true)]
    [InlineData(StartupKind.ScheduledTask, true)]
    [InlineData(StartupKind.RunKey, false)]
    public void WithoutAdministratorRights_OnlyTheUsersOwnProgramsChange(StartupKind kind, bool machineWide)
    {
        var item = _store.Add("Tool", kind, machineWide);

        var report = Run(Planner(administrator: false), enable: false, ExecutionMode.Apply, answer: true, item);

        var needsAdmin = machineWide || kind == StartupKind.ScheduledTask;
        var result = Assert.Single(report.Results);
        Assert.Equal(needsAdmin ? ChangeOutcome.Blocked : ChangeOutcome.Applied, result.Outcome);
        if (needsAdmin)
        {
            Assert.Equal(Text.Get(TextKeys.SafetyReasonNeedsAdmin), result.Detail);
            Assert.Empty(_store.Changes);
        }
    }

    [Fact]
    public void OutsideWindows_NothingChanges()
    {
        var item = _store.Add("Tool");

        var report = Run(Planner(windows: false), enable: false, ExecutionMode.Apply, answer: true, item);

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
        Assert.Empty(_store.Changes);
    }

    [Fact]
    public void AnItemThatIsGone_IsReportedAsNotFound()
    {
        var item = _store.Add("Tool");
        _store.Remove(item);

        var report = Run(Planner(), enable: false, ExecutionMode.Apply, answer: true, item);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.NotFound, result.Outcome);
        Assert.Equal(Text.Get(TextKeys.StartupReasonGone), result.Detail);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnItemAlreadyInTheWantedState_IsNotChangedAgain(bool enabled)
    {
        var item = _store.Add("Tool", enabled: enabled);

        var report = Run(Planner(), enable: enabled, ExecutionMode.Apply, answer: true, item);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.NotFound, result.Outcome);
        Assert.Equal(Text.Get(enabled ? TextKeys.StartupReasonAlreadyEnabled : TextKeys.StartupReasonAlreadyDisabled), result.Detail);
        Assert.Empty(_store.Changes);
    }

    [Fact]
    public void AStateThatCannotBeRead_BlocksTheChangeWithoutThrowing()
    {
        var item = _store.Add("Tool");
        _store.ReadFailure = new COMException("Access is denied.");

        var report = Run(Planner(), enable: false, ExecutionMode.Apply, answer: true, item);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Blocked, result.Outcome);
        Assert.Contains("Access is denied.", result.Detail, StringComparison.Ordinal);
        Assert.Empty(_store.Changes);
    }

    [Fact]
    public void AnyErrorWhileReading_BlocksTheChangeWithoutThrowing()
    {
        var item = _store.Add("Tool");
        _store.ReadFailure = new ArgumentException("odd value");

        var report = Run(Planner(), enable: false, ExecutionMode.Simulate, answer: true, item);

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
    }

    [Fact]
    public void AChangeWindowsDidNotKeep_IsAFailure()
    {
        var item = _store.Add("Tool");
        _store.IgnoreChanges = true;

        var report = Run(Planner(), enable: false, ExecutionMode.Apply, answer: true, item);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Failed, result.Outcome);
        Assert.Equal(Text.Get(TextKeys.StartupNotKept), result.Detail);
    }

    [Fact]
    public void EveryChange_IsWrittenToTheLog()
    {
        var a = _store.Add("A");
        var b = _store.Add("B", enabled: false);

        Run(Planner(), enable: false, ExecutionMode.Apply, answer: true, a, b);

        Assert.Equal(2, _log.Entries.Count);
        Assert.Equal(ChangeOutcome.Applied, _log.Entries[0].Outcome);
        Assert.Equal(ChangeOutcome.NotFound, _log.Entries[1].Outcome);
        Assert.All(_log.Entries, e => Assert.Equal(Text.Get(TextKeys.StartupPlanDisable), e.Action));
    }

    [Fact]
    public void Target_NamesTheItemAndWhereItIs()
    {
        var item = _store.Add("Tool");

        var plan = Planner().Plan([item], enable: false);

        Assert.Equal("Tool (test)", Assert.Single(plan.Preview()).Change.Target);
        Assert.Equal(Text.Get(TextKeys.StartupPlanDisable), plan.Title);
        Assert.Equal(Text.Get(TextKeys.StartupPlanEnable), Planner().Plan([item], enable: true).Title);
    }

    [Fact]
    public void Read_ReturnsWhatTheStoreHas()
    {
        _store.Add("A");
        _store.Add("Task", StartupKind.ScheduledTask, machineWide: true);
        _store.Problems.Add("tasks unreadable");

        var list = Planner().Read();

        Assert.Equal(2, list.Entries.Count);
        Assert.Equal(["tasks unreadable"], list.Problems);
        Assert.NotNull(list.Find(@"task:\Vendor\Task"));
    }

    [Fact]
    public void UnavailableStore_ReadsNothingAndChangesNothing()
    {
        var store = new UnavailableStartupStore();
        var entry = new StartupEntry("run:HKCU:x", StartupKind.RunKey, "x", "x.exe", "test", false, true, "x");

        Assert.Empty(store.ReadAll().Entries);
        Assert.Single(store.ReadAll().Problems);
        Assert.Null(store.ReadStatus(entry));
        Assert.Throws<PlatformNotSupportedException>(() => store.SetEnabled(entry, false));
    }
}
