using Vetrino.Core;

namespace Vetrino.Core.Tests;

public class AppInfoTests
{
    [Fact]
    public void Name_IsVetrino()
    {
        Assert.Equal("Vetrino", AppInfo.Name);
    }

    [Fact]
    public void Version_HasNoBuildMetadata()
    {
        Assert.False(string.IsNullOrWhiteSpace(AppInfo.Version));
        Assert.DoesNotContain("+", AppInfo.Version, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0.1.0-dev+3f2a9c1", "0.1.0-dev")]
    [InlineData("0.1.0", "0.1.0")]
    [InlineData("1.2.3+abc", "1.2.3")]
    public void NormalizeVersion_StripsBuildMetadata(string informational, string expected)
    {
        Assert.Equal(expected, AppInfo.NormalizeVersion(informational, null));
    }

    [Theory]
    [InlineData("0.2.0-dev", "0.2.0", "dev")]
    [InlineData("1.0.0-rc.1", "1.0.0", "rc.1")]
    [InlineData("0.2.0", "0.2.0", null)]
    [InlineData("1.0.0-", "1.0.0", null)]
    [InlineData("", "", null)]
    public void SplitVersion_SeparatesTheNumberFromThePreReleaseLabel(string version, string number, string? preRelease)
    {
        Assert.Equal((number, preRelease), AppInfo.SplitVersion(version));
    }

    [Fact]
    public void SplitVersion_OfTheRunningVersion_KeepsTheNumber()
    {
        var (number, _) = AppInfo.SplitVersion(AppInfo.Version);

        Assert.False(string.IsNullOrWhiteSpace(number));
        Assert.DoesNotContain("-", number, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NormalizeVersion_FallsBackToAssemblyVersion(string? informational)
    {
        Assert.Equal("2.5.1", AppInfo.NormalizeVersion(informational, new Version(2, 5, 1, 0)));
    }

    [Fact]
    public void NormalizeVersion_WithoutAnyVersion_ReturnsZero()
    {
        Assert.Equal("0.0.0", AppInfo.NormalizeVersion(null, null));
    }
}
