using Vetrino.Core.Repairs;

namespace Vetrino.Core.Tests.Repairs;

public class RepairCatalogTests
{
    [Fact]
    public void EveryRepair_IsListedOnce()
    {
        Assert.Equal(Enum.GetValues<RepairId>().Order(), RepairCatalog.All.Select(r => r.Id).Order());
    }

    [Fact]
    public void EveryRepair_HasReadableTexts()
    {
        foreach (var info in RepairCatalog.All)
        {
            Assert.False(info.Title.StartsWith('['), info.CliName);
            Assert.False(info.Description.StartsWith('['), info.CliName);
            Assert.False(info.Warning?.StartsWith('[') ?? false, info.CliName);
        }
    }

    [Fact]
    public void CliNames_AreUniqueLowercaseWords()
    {
        var names = RepairCatalog.All.Select(r => r.CliName).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.All(names, n => Assert.Matches("^[a-z]+$", n));
    }

    [Theory]
    [InlineData("sfc", RepairId.SystemFiles)]
    [InlineData("SFC", RepairId.SystemFiles)]
    [InlineData(" network ", RepairId.Network)]
    [InlineData("temp", RepairId.TempFiles)]
    [InlineData("restore", RepairId.RestorePoint)]
    public void Find_IgnoresCaseAndSpaces(string typed, RepairId expected)
    {
        Assert.Equal(expected, RepairCatalog.Find(typed)?.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("explode")]
    public void Find_UnknownNameIsNull(string? typed)
    {
        Assert.Null(RepairCatalog.Find(typed));
    }

    [Fact]
    public void RenamableFolders_AreOnlyTheWindowsUpdateOnes()
    {
        var environment = new RepairEnvironment { WindowsDirectory = @"C:\Windows", SystemDirectory = @"C:\Windows\System32" };

        Assert.Equal([@"C:\Windows\SoftwareDistribution", @"C:\Windows\System32\catroot2"], environment.RenamableFolders);
    }
}
