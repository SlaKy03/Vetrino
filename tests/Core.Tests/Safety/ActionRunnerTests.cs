using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;

namespace Vetrino.Core.Tests.Safety;

public class ActionRunnerTests
{
    private readonly MemoryActionLog _log = new();

    private RunReport Run(ExecutionMode mode, bool answer, out FakePrompt prompt, params IChange[] changes)
    {
        prompt = new FakePrompt(answer);
        var runner = new ActionRunner(_log, prompt);
        return runner.Run(new ActionPlan("Test action", changes), mode);
    }

    [Fact]
    public void Simulate_NeverAppliesAndNeverAsks()
    {
        var change = new FakeChange("a");

        var report = Run(ExecutionMode.Simulate, true, out var prompt, change);

        Assert.Equal(0, change.ApplyCount);
        Assert.Equal(0, prompt.Calls);
        Assert.Equal(ChangeOutcome.Simulated, Assert.Single(report.Results).Outcome);
    }

    [Fact]
    public void Simulate_IsWrittenToTheLog()
    {
        Run(ExecutionMode.Simulate, true, out _, new FakeChange("a"), new FakeChange("b"));

        Assert.Equal(2, _log.Entries.Count);
        Assert.All(_log.Entries, e =>
        {
            Assert.Equal(ExecutionMode.Simulate, e.Mode);
            Assert.Equal(ChangeOutcome.Simulated, e.Outcome);
            Assert.Equal("Test action", e.Action);
        });
    }

    [Fact]
    public void Apply_Confirmed_AppliesEveryReadyChange()
    {
        var a = new FakeChange("a");
        var b = new FakeChange("b");

        var report = Run(ExecutionMode.Apply, true, out var prompt, a, b);

        Assert.Equal(1, prompt.Calls);
        Assert.Equal(1, a.ApplyCount);
        Assert.Equal(1, b.ApplyCount);
        Assert.Equal(2, report.Count(ChangeOutcome.Applied));
        Assert.Equal("done a", report.Results[0].Detail);
    }

    [Fact]
    public void Apply_Declined_TouchesNothingAndLogsCancelled()
    {
        var change = new FakeChange("a");

        var report = Run(ExecutionMode.Apply, false, out _, change);

        Assert.Equal(0, change.ApplyCount);
        Assert.True(report.WasCancelled);
        Assert.Equal(ChangeOutcome.Cancelled, Assert.Single(_log.Entries).Outcome);
    }

    [Fact]
    public void Apply_ShowsTheWholeListIncludingSkippedChanges()
    {
        var ready = new FakeChange("ready");
        var blocked = new FakeChange("blocked", ChangeCheck.Blocked("protected"));

        Run(ExecutionMode.Apply, true, out var prompt, ready, blocked);

        Assert.Equal(new[] { "ready", "blocked" }, prompt.Shown.Select(p => p.Change.Target));
    }

    [Fact]
    public void Blocked_IsNeverApplied()
    {
        var blocked = new FakeChange("blocked", ChangeCheck.Blocked("protected"));
        var ready = new FakeChange("ready");

        var report = Run(ExecutionMode.Apply, true, out _, blocked, ready);

        Assert.Equal(0, blocked.ApplyCount);
        Assert.Equal(ChangeOutcome.Blocked, report.Results[0].Outcome);
        Assert.Equal("protected", report.Results[0].Detail);
        Assert.Equal(ChangeOutcome.Applied, report.Results[1].Outcome);
    }

    [Fact]
    public void NothingReady_DoesNotAsk()
    {
        var missing = new FakeChange("missing", ChangeCheck.NotFound());

        var report = Run(ExecutionMode.Apply, true, out var prompt, missing);

        Assert.Equal(0, prompt.Calls);
        Assert.Equal(ChangeOutcome.NotFound, Assert.Single(report.Results).Outcome);
    }

    [Fact]
    public void ChangeThatBecomesBlockedAfterConfirmation_IsNotApplied()
    {
        var change = new FakeChange("a");
        change.Checks.Clear();
        change.Checks.Enqueue(ChangeCheck.Ready);
        change.Checks.Enqueue(ChangeCheck.Blocked("now protected"));

        var report = Run(ExecutionMode.Apply, true, out _, change);

        Assert.Equal(0, change.ApplyCount);
        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
    }

    [Fact]
    public void Failure_IsLoggedAndTheOtherChangesStillRun()
    {
        var failing = new FakeChange("bad") { Failure = new IOException("disk error") };
        var good = new FakeChange("good");

        var report = Run(ExecutionMode.Apply, true, out _, failing, good);

        Assert.True(report.HasFailures);
        Assert.Equal(ChangeOutcome.Failed, report.Results[0].Outcome);
        Assert.Equal("disk error", report.Results[0].Detail);
        Assert.Equal(1, good.ApplyCount);
        Assert.Equal(ChangeOutcome.Failed, _log.Entries[0].Outcome);
    }

    [Fact]
    public void ACheckThatThrows_BlocksThatChangeOnly()
    {
        var unreadable = new FakeChange("unreadable") { CheckFailure = new UnauthorizedAccessException("access denied") };
        var good = new FakeChange("good");

        var report = Run(ExecutionMode.Apply, true, out var prompt, unreadable, good);

        Assert.Equal(0, unreadable.ApplyCount);
        Assert.Equal(ChangeOutcome.Blocked, report.Results[0].Outcome);
        Assert.Contains("access denied", report.Results[0].Detail, StringComparison.Ordinal);
        Assert.Equal(1, good.ApplyCount);
        Assert.Equal(2, prompt.Shown.Count);
        Assert.Equal(2, _log.Entries.Count);
    }

    [Fact]
    public void ALogThatCannotBeWritten_StopsTheRunWithoutCallingTheAppliedChangeFailed()
    {
        var first = new FakeChange("first");
        var second = new FakeChange("second");
        var runner = new ActionRunner(new FailingLog(), new FakePrompt(true));

        Assert.Throws<IOException>(() => runner.Run(new ActionPlan("Test action", [first, second]), ExecutionMode.Apply));

        Assert.Equal(1, first.ApplyCount);
        Assert.Equal(0, second.ApplyCount);
    }

    [Fact]
    public void EntriesOfOneRun_ShareTheRunId()
    {
        Run(ExecutionMode.Simulate, true, out _, new FakeChange("a"), new FakeChange("b"));
        Run(ExecutionMode.Simulate, true, out _, new FakeChange("c"));

        var runIds = _log.Entries.Select(e => e.RunId).ToList();
        Assert.Equal(runIds[0], runIds[1]);
        Assert.NotEqual(runIds[0], runIds[2]);
    }

    [Fact]
    public void Plan_RequiresATitle()
    {
        Assert.Throws<ArgumentException>(() => new ActionPlan(" ", []));
    }

    private sealed class FailingLog : IActionLog
    {
        public void Write(ActionLogEntry entry) => throw new IOException("disk full");
    }
}
