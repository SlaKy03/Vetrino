using Vetrino.Core.Safety;

namespace Vetrino.Core.Tests.Safety;

public class SafetyTextTests
{
    [Fact]
    public void EveryKind_HasText()
    {
        foreach (var kind in Enum.GetValues<ChangeKind>())
        {
            Assert.False(SafetyText.Describe(kind).StartsWith('['), kind.ToString());
        }
    }

    [Fact]
    public void EveryOutcome_HasText()
    {
        foreach (var outcome in Enum.GetValues<ChangeOutcome>())
        {
            Assert.False(SafetyText.Describe(outcome).StartsWith('['), outcome.ToString());
        }
    }

    private sealed class LostForGood(string target, string warning, ChangeCheck? check = null) : IIrreversibleChange
    {
        public ChangeKind Kind => ChangeKind.DeleteProfile;

        public string Target { get; } = target;

        public string Warning { get; } = warning;

        public ChangeCheck Check() => check ?? ChangeCheck.Ready;

        public string? Apply() => null;
    }

    private static PlannedChange Planned(IChange change) => new(change, change.Check());

    [Fact]
    public void Warnings_AreEmptyWhenEverythingCanBeUndone() =>
        Assert.Empty(SafetyText.Warnings([Planned(new FakeChange("a")), Planned(new FakeChange("b"))]));

    [Fact]
    public void Warnings_ListEachWarningOnceInPlanOrder()
    {
        var warnings = SafetyText.Warnings(
        [
            Planned(new LostForGood("ada", "No backup of profiles.")),
            Planned(new FakeChange("file")),
            Planned(new LostForGood("printer", "Documents are lost.")),
            Planned(new LostForGood("bob", "No backup of profiles.")),
        ]);

        Assert.Equal(["No backup of profiles.", "Documents are lost."], warnings);
    }

    [Fact]
    public void Warnings_IgnoreChangesThatWillBeSkipped() =>
        Assert.Empty(SafetyText.Warnings([Planned(new LostForGood("ada", "No backup.", ChangeCheck.Blocked("signed in")))]));

    [Fact]
    public void DescribeLine_MarksOnlyWhatCannotBeUndone()
    {
        Assert.EndsWith("ada (cannot be undone)", SafetyText.DescribeLine(new LostForGood("ada", "No backup.")), StringComparison.Ordinal);
        Assert.EndsWith(": file", SafetyText.DescribeLine(new FakeChange("file")), StringComparison.Ordinal);
    }
}
