using System.Globalization;
using Vetrino.Core.Events;
using Vetrino.Core.Repairs;

namespace Vetrino.Core.Tests.Events;

public class EventAdviceCombineTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    private static readonly (EventTopic Topic, StopCause Cause)[] EveryProblem =
    [
        .. Enum.GetValues<EventTopic>()
            .SelectMany(topic => Enum.GetValues<StopCause>().Select(cause => (topic, cause))),
    ];

    private static EventTableRow Row(EventTopic? topic, StopCause cause = StopCause.Unknown, int count = 1, string name = "n") =>
        new(topic is null ? "Repeating errors" : "Kind", name, count, EventSamples.Now, string.Empty, string.Empty, topic, cause);

    private static List<AdviceStep> Steps(params (EventTopic Topic, StopCause Cause)[] problems) =>
        EventAdvice.Combine(problems).Select(i => i.Step).ToList();

    [Fact]
    public void Sequence_HasEveryStepExactlyOnce()
    {
        Assert.Equal(Enum.GetValues<AdviceStep>().Length, EventAdvice.Sequence.Count);
        Assert.Equal(Enum.GetValues<AdviceStep>().OrderBy(s => s), EventAdvice.Sequence.OrderBy(s => s));
    }

    [Fact]
    public void Combine_OfNothing_IsEmpty()
    {
        Assert.Empty(EventAdvice.Combine([]));
    }

    [Fact]
    public void Combine_OfOneProblem_HasTheSameStepsAsThatProblem()
    {
        foreach (var (topic, cause) in EveryProblem)
        {
            var alone = EventAdvice.For(topic, cause).Select(i => i.Step).Order();
            Assert.Equal(alone, Steps((topic, cause)).Order());
        }
    }

    [Fact]
    public void Combine_NeverRepeatsAStep_AndKeepsTheRepairOfEachStep()
    {
        var items = EventAdvice.Combine(EveryProblem);

        Assert.Equal(items.Count, items.Select(i => i.Step).Distinct().Count());
        Assert.All(items, i => Assert.Equal(EventAdvice.RepairOf(i.Step), i.Repair));
    }

    [Fact]
    public void Combine_PutsBackupAndRestorePointFirst_AndDismBeforeSfc()
    {
        var steps = Steps(EveryProblem);

        Assert.Equal(AdviceStep.Backup, steps[0]);
        Assert.Equal(AdviceStep.RestorePoint, steps[1]);
        Assert.True(steps.IndexOf(AdviceStep.ComponentStore) < steps.IndexOf(AdviceStep.SystemFiles));
        Assert.True(steps.IndexOf(AdviceStep.SystemFiles) < steps.IndexOf(AdviceStep.WindowsUpdates));
    }

    [Fact]
    public void Combine_KeepsTheOrderOfTheRepairsThatEachProblemHasOnItsOwn()
    {
        var all = Steps(EveryProblem);
        RepairId[] repairs = [RepairId.RestorePoint, RepairId.ComponentStore, RepairId.SystemFiles, RepairId.WindowsUpdate];

        foreach (var (topic, cause) in EveryProblem)
        {
            var own = EventAdvice.For(topic, cause).Where(i => i.Repair is not null).Select(i => i.Step).ToList();
            var merged = all.Where(own.Contains).ToList();
            Assert.Equal(own.OrderBy(s => Array.IndexOf(repairs, EventAdvice.RepairOf(s)!.Value)), merged);
        }
    }

    [Fact]
    public void Combine_OfTwoProblems_JoinsTheirStepsInTheRightOrder()
    {
        // A driver problem and a failed update share the restore point, DISM and SFC; each adds a step of its own.
        var steps = Steps((EventTopic.Driver, StopCause.Unknown), (EventTopic.Update, StopCause.Unknown));

        Assert.Equal(
            new[] { AdviceStep.RestorePoint, AdviceStep.Drivers, AdviceStep.ComponentStore, AdviceStep.SystemFiles, AdviceStep.ResetWindowsUpdate },
            steps);
    }

    [Fact]
    public void Combine_DoesNotDependOnTheOrderOfTheProblems()
    {
        var forward = Steps(EveryProblem);
        var backward = Steps([.. Enumerable.Reverse(EveryProblem)]);

        Assert.Equal(forward, backward);
    }

    [Fact]
    public void Combine_AManuallyStartedCrashAddsNothing()
    {
        Assert.Empty(Steps((EventTopic.BlueScreen, StopCause.Manual)));
        Assert.Equal(
            Steps((EventTopic.Disk, StopCause.Unknown)),
            Steps((EventTopic.Disk, StopCause.Unknown), (EventTopic.BlueScreen, StopCause.Manual)));
    }

    [Fact]
    public void AllAdvice_NumbersTheStepsAndLeavesOutRepeatingErrors()
    {
        var builder = new EventsTableBuilder(English);
        var rows = new[] { Row(EventTopic.Disk), Row(EventTopic.Service), Row(null, count: 5) };

        var lines = builder.AllAdvice(rows);

        Assert.Equal(Enumerable.Range(1, lines.Count), lines.Select(l => l.Number));
        Assert.All(lines, l => Assert.False(string.IsNullOrWhiteSpace(l.Text)));
        Assert.Equal(
            EventAdvice.Combine([(EventTopic.Disk, StopCause.Unknown), (EventTopic.Service, StopCause.Unknown)]).Select(i => i.Repair),
            lines.Select(l => l.Repair));
    }

    [Fact]
    public void AllAdvice_RepeatingErrorsOnly_HasNoSteps()
    {
        Assert.Empty(new EventsTableBuilder(English).AllAdvice([Row(null)]));
        Assert.Empty(new EventsTableBuilder(English).AllAdvice([]));
    }

    [Fact]
    public void AllAdvice_UsesTheCauseOfEachBlueScreenLine()
    {
        var builder = new EventsTableBuilder(English);

        var memory = builder.AllAdvice([Row(EventTopic.BlueScreen, StopCause.Memory)]);
        var graphics = builder.AllAdvice([Row(EventTopic.BlueScreen, StopCause.Graphics)]);
        var both = builder.AllAdvice([Row(EventTopic.BlueScreen, StopCause.Memory), Row(EventTopic.BlueScreen, StopCause.Graphics)]);

        Assert.Contains(memory, l => l.Text.Contains("mdsched.exe", StringComparison.Ordinal));
        Assert.DoesNotContain(memory, l => l.Text.Contains("graphics driver", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(both, l => l.Text.Contains("mdsched.exe", StringComparison.Ordinal));
        Assert.Contains(both, l => l.Text.Contains("graphics driver", StringComparison.OrdinalIgnoreCase));
        Assert.True(both.Count < memory.Count + graphics.Count, "the shared steps are listed once");
    }

    [Fact]
    public void AllSeen_CountsTheLinesAndTheEvents()
    {
        var seen = new EventsTableBuilder(English).AllSeen([Row(EventTopic.Disk, count: 1200), Row(EventTopic.Service, count: 30), Row(null, count: 5)]);

        Assert.Equal("3 line(s), 1,235 event(s) in total", seen);
    }

    [Fact]
    public void AllCopyText_HasEveryLineAndTheNumberedSteps()
    {
        var builder = new EventsTableBuilder(English);
        var rows = new[]
        {
            Row(EventTopic.Disk, name: "disk (7)"),
            Row(EventTopic.Service, name: "Service Control Manager (7034)"),
            Row(null, name: "SomeProvider (9)"),
        };

        var text = builder.AllCopyText(rows);

        Assert.StartsWith("All problems in the table", text, StringComparison.Ordinal);
        Assert.Contains("Kind: disk (7): ", text, StringComparison.Ordinal);
        Assert.Contains("Kind: Service Control Manager (7034): ", text, StringComparison.Ordinal);
        Assert.Contains("Repeating errors: SomeProvider (9): ", text, StringComparison.Ordinal);
        Assert.Contains("What to do", text, StringComparison.Ordinal);
        Assert.Contains("1. ", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AllCopyText_WithoutSteps_HasNoStepsTitle()
    {
        var text = new EventsTableBuilder(English).AllCopyText([Row(null)]);

        Assert.DoesNotContain("What to do", text, StringComparison.Ordinal);
    }
}
