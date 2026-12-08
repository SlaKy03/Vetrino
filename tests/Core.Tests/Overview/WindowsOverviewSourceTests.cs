using System.Runtime.Versioning;
using Vetrino.Core.Overview;
using Vetrino.Core.Overview.Windows;

namespace Vetrino.Core.Tests.Overview;

/// <summary>Reads the real machine. On Windows (the CI runner) every section must work.</summary>
[SupportedOSPlatform("windows")]
public class WindowsOverviewSourceTests
{
    private static string Describe(PcOverview overview) =>
        string.Join("; ", overview.Problems.Select(p => $"{p.Section}: {p.Message}"));

    [Fact]
    public void Collect_OnWindows_ReadsEverySection()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var overview = OverviewCollector.Collect(new WindowsOverviewSource());

        Assert.True(overview.Problems.Count == 0, Describe(overview));
        Assert.Equal(Environment.MachineName, overview.Computer!.Name);
        Assert.StartsWith("Windows", overview.Windows!.ProductName, StringComparison.Ordinal);
        Assert.NotEmpty(overview.Hardware!.Processors);
        Assert.True(overview.Memory!.TotalBytes > 0);
        Assert.NotEmpty(overview.Disks!.Volumes);
        Assert.NotNull(overview.Startup);
        Assert.Equal(6, overview.Security!.Count);
    }

    [Fact]
    public void Report_OnWindows_RendersWithoutErrors()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var overview = OverviewCollector.Collect(new WindowsOverviewSource());

        var html = Vetrino.Core.Overview.Report.HtmlReport.Render(overview);

        Assert.Contains(Environment.MachineName, html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CreateDefault_OnWindows_GivesTheWindowsSource()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.IsType<WindowsOverviewSource>(OverviewSources.CreateDefault());
    }

    [Fact]
    public void CreateDefault_OffWindows_IsNotSupported()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Not Windows only");

        Assert.Throws<PlatformNotSupportedException>(OverviewSources.CreateDefault);
    }
}
