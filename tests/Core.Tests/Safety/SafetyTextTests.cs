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
}
