using Vetrino.Core.Repairs;

namespace Vetrino.Core.Tests.Repairs;

public class QuickActionsTests
{
    [Fact]
    public void EveryQuickAction_IsARepairOfTheCatalog()
    {
        Assert.All(QuickActions.All, id => Assert.Contains(RepairCatalog.All, r => r.Id == id));
    }

    [Fact]
    public void QuickActions_AreListedOnce()
    {
        Assert.Equal(QuickActions.All.Count, QuickActions.All.Distinct().Count());
    }

    [Fact]
    public void TheRestorePoint_ComesBeforeTheRepairsThatChangeThings()
    {
        Assert.Equal(RepairId.RestorePoint, QuickActions.All[0]);
    }

    [Fact]
    public void QuickActions_NeverIncludeARepairThatNeedsARestart()
    {
        Assert.All(QuickActions.All, id => Assert.False(RepairCatalog.Get(id).NeedsRestart));
    }
}
