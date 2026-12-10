using Vetrino.Core.Programs;

namespace Vetrino.Core.Tests.Programs;

public class ProgramRiskTests
{
    private static ProgramAssessment Assess(string name, string uninstall = @"""C:\Program Files\Tool\uninstall.exe""", bool noRemove = false, bool msi = false) =>
        ProgramRisk.Assess(ProgramRulesTests.Program(name, uninstall, noRemove: noRemove, msi: msi));

    [Fact]
    public void AnOrdinaryProgram_IsSafe_AndNeedsNoRestart()
    {
        var result = Assess("Notes");

        Assert.Equal(ProgramRiskLevel.Safe, result.Level);
        Assert.False(result.RestartLikely);
    }

    [Theory]
    [InlineData("Microsoft Visual C++ 2015-2022 Redistributable (x64)")]
    [InlineData("Microsoft .NET Runtime - 8.0.1")]
    [InlineData("Java 8 Update 401")]
    public void SharedRuntimes_NeedCare(string name) =>
        Assert.Equal(ProgramRiskLevel.Caution, Assess(name).Level);

    [Theory]
    [InlineData("Contoso VPN Client")]
    [InlineData("Fabrikam Endpoint Security")]
    [InlineData("Oracle VirtualBox 7.0")]
    public void SecurityAndVirtualizationTools_NeedCare_AndLikelyRestart(string name)
    {
        var result = Assess(name);

        Assert.Equal(ProgramRiskLevel.Caution, result.Level);
        Assert.True(result.RestartLikely);
    }

    [Theory]
    [InlineData("Vendor Driver Manager")]
    [InlineData("Intel(R) Chipset Device Software")]
    public void DriversAndFirmwareTools_AreNotAdvised(string name)
    {
        var result = Assess(name);

        Assert.Equal(ProgramRiskLevel.Avoid, result.Level);
        Assert.True(result.RestartLikely);
    }

    [Fact]
    public void ProtectedProgramsAndThoseThatRefuse_AreNotAdvised()
    {
        Assert.Equal(ProgramRiskLevel.Avoid, Assess("Microsoft Edge").Level);
        Assert.Equal(ProgramRiskLevel.Avoid, Assess("Tool", noRemove: true).Level);
        Assert.Equal(ProgramRiskLevel.Avoid, Assess("Tool", uninstall: string.Empty).Level);
    }
}
