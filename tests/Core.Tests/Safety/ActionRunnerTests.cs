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

    private sealed class PutBackChange(string target) : IRestoreStep
    {
        public ChangeKind Kind => ChangeKind.StartService;

        public string Target { get; } = target;

        public bool PutsBack => true;

        public int ApplyCount { get; private set; }

        public ChangeCheck Check() => ChangeCheck.Ready;

        public string? Apply()
        {
            ApplyCount++;
            return null;
        }
    }

    /// <summary>A log that works for a number of entries and then fails, like a disk that fills up.</summary>
    private sealed class FullDiskLog(int working) : IActionLog
    {
        private int _written;

        public void Write(ActionLogEntry entry)
        {
            if (_written++ >= working)
            {
                throw new IOException("There is not enough space on the disk.");
            }
        }
    }

    [Fact]
    public void WhenTheLogBreaks_TheRunStopsButWhatWasStoppedIsStartedAgain()
    {
        var stop = new FakeChange("stop service");
        var work = new FakeChange("work");
        var start = new PutBackChange("start service");
        var runner = new ActionRunner(new FullDiskLog(working: 1), new FakePrompt(true));

        Assert.Throws<IOException>(() => runner.Run(new ActionPlan("Test action", [stop, work, start]), ExecutionMode.Apply));

        Assert.Equal(1, stop.ApplyCount);
        Assert.Equal(1, work.ApplyCount);
        Assert.Equal(1, start.ApplyCount);
    }

    [Fact]
    public void WhenTheLogBreaks_OnlyStepsThatPutBackAreStillRun()
    {
        var first = new FakeChange("a");
        var later = new FakeChange("b");
        var runner = new ActionRunner(new FullDiskLog(working: 0), new FakePrompt(true));

        Assert.Throws<IOException>(() => runner.Run(new ActionPlan("Test action", [first, later]), ExecutionMode.Apply));

        Assert.Equal(0, later.ApplyCount);
    }

    [Fact]
    public void WhenTheLogBreaksInASimulation_NothingIsApplied()
    {
        var start = new PutBackChange("start service");
        var runner = new ActionRunner(new FullDiskLog(working: 0), new FakePrompt(true));

        Assert.Throws<IOException>(() => runner.Run(new ActionPlan("Test action", [new FakeChange("a"), start]), ExecutionMode.Simulate));

        Assert.Equal(0, start.ApplyCount);
    }

    [Fact]
    public void APlanThatStopsAtTheFirstFailure_SkipsTheRestButStillPutsBack()
    {
        var broken = new FakeChange("stop service") { Failure = new InvalidOperationException("Access is denied") };
        var work = new FakeChange("rename folder");
        var start = new PutBackChange("start service");
        var runner = new ActionRunner(_log, new FakePrompt(true));

        var report = runner.Run(new ActionPlan("Test action", [broken, work, start]) { StopsAtFirstFailure = true }, ExecutionMode.Apply);

        Assert.Equal(0, work.ApplyCount);
        Assert.Equal(1, start.ApplyCount);
        Assert.Equal(
            [ChangeOutcome.Failed, ChangeOutcome.Blocked, ChangeOutcome.Applied],
            report.Results.Select(r => r.Outcome));
    }

    [Fact]
    public void ByDefault_APlanKeepsGoingAfterAFailure()
    {
        var broken = new FakeChange("a") { Failure = new InvalidOperationException("no") };
        var next = new FakeChange("b");

        Run(ExecutionMode.Apply, true, out _, broken, next);

        Assert.Equal(1, next.ApplyCount);
    }
}
