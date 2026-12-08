using Vetrino.Core.Overview.Windows;

namespace Vetrino.Core.Tests.Overview;

public class WindowsHelpersTests
{
    [Theory]
    [InlineData("Windows 10 Pro", 22631, "Windows 11 Pro")]
    [InlineData("Windows 10 Pro", 19045, "Windows 10 Pro")]
    [InlineData("Windows 11 Home", 26100, "Windows 11 Home")]
    [InlineData("Windows 10 Enterprise", 22000, "Windows 11 Enterprise")]
    [InlineData(null, null, "Windows")]
    public void ProductName_FixesWindows11(string? registry, int? build, string expected)
    {
        Assert.Equal(expected, WindowsNames.ProductName(registry, build));
    }

    [Theory]
    [InlineData("26100", 1234, "26100.1234")]
    [InlineData("19045", null, "19045")]
    [InlineData(null, 5, "?")]
    public void BuildText_AppendsTheRevision(string? build, int? revision, string expected)
    {
        Assert.Equal(expected, WindowsNames.BuildText(build, revision));
    }

    [Theory]
    [InlineData(397568L, true, true)]
    [InlineData(397584L, true, false)]
    [InlineData(393472L, false, true)]
    [InlineData(266240L, true, true)]
    [InlineData(0L, false, true)]
    public void SecurityCenterState_DecodesTheProductState(long state, bool enabled, bool upToDate)
    {
        var decoded = SecurityCenterState.Decode(state);

        Assert.Equal(enabled, decoded.IsEnabled);
        Assert.Equal(upToDate, decoded.IsUpToDate);
    }

    [Fact]
    public void CimDate_ParsesDateAndOffset()
    {
        var parsed = CimDate.TryParse("20240301000000.000000+060");

        Assert.Equal(new DateTimeOffset(2024, 3, 1, 0, 0, 0, TimeSpan.FromHours(1)), parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a date")]
    [InlineData("2024")]
    public void CimDate_BadText_GivesNull(string? text)
    {
        Assert.Null(CimDate.TryParse(text));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(new byte[0], true)]
    [InlineData(new byte[] { 2, 0, 0 }, true)]
    [InlineData(new byte[] { 6, 0, 0 }, true)]
    [InlineData(new byte[] { 3, 0, 0 }, false)]
    public void StartupApproved_EvenFirstByteMeansEnabled(byte[]? data, bool enabled)
    {
        Assert.Equal(enabled, StartupApproval.IsEnabled(data));
    }
}
