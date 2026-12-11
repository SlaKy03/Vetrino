using System.Globalization;
using Vetrino.Core.Overview;
using Vetrino.Core.Overview.Report;

namespace Vetrino.Core.Tests.Overview;

public class HtmlReportTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static string Render(IOverviewSource source) => HtmlReport.Render(OverviewCollector.Collect(source), English);

    [Fact]
    public void Render_IsACompleteHtmlDocumentWithTheComputerName()
    {
        var html = Render(new SampleSource());

        Assert.StartsWith("<!DOCTYPE html>", html, StringComparison.Ordinal);
        Assert.Contains("<html lang=\"en-US\">", html, StringComparison.Ordinal);
        Assert.Contains("<title>Vetrino report: OFFICE-PC</title>", html, StringComparison.Ordinal);
        Assert.Contains("Windows 11 Pro", html, StringComparison.Ordinal);
        Assert.EndsWith("</html>\n", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_ShowsTheBatterySectionWhenThePcHasABattery()
    {
        var unit = new BatteryUnit("DELL 9JM71", "SMP", "LION", 50_000, 42_500, 21_250, 312, BatteryState.Discharging);

        var html = Render(new SampleSource { Battery = new BatteryInfo([unit]) });

        Assert.Contains("85% of the original capacity", html, StringComparison.Ordinal);
        Assert.Contains("Lithium-ion", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_EncodesTextFromThePc()
    {
        var html = Render(new SampleSource { ComputerName = "<script>alert(1)</script>&" });

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;&amp;", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_IsSelfContained()
    {
        var html = Render(new SampleSource());

        Assert.DoesNotContain("http://", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("https://", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<link", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("default-src 'none'", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_HealthyPc_SaysNothingNeedsAttention()
    {
        var html = Render(new SampleSource());

        Assert.Contains("Nothing needs attention.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"warn\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_WarningRows_HaveTheStatusWrittenForScreenReaders()
    {
        var html = Render(new SampleSource
        {
            Security = [new SecurityCheck(SecurityCheckKind.Firewall, SecurityStatus.Warning, "Public")],
        });

        Assert.Contains("<span class=\"sr\">Needs attention. </span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_WarningsAreCountedAndListed()
    {
        var source = new SampleSource
        {
            Volumes = [new Volume(@"D:\", "Data", "NTFS", 1000, 10)],
            Security = [new SecurityCheck(SecurityCheckKind.Firewall, SecurityStatus.Warning, "Public")],
        };

        var html = Render(source);

        Assert.Contains("Items to check: 2", html, StringComparison.Ordinal);
        Assert.Contains("<strong>Disks</strong> – D:\\ (Data)", html, StringComparison.Ordinal);
        Assert.Contains("<strong>Security</strong> – Firewall: Off for some network types (Public)", html, StringComparison.Ordinal);
        Assert.Contains("class=\"warn\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_ASectionThatFailed_AppearsAsAWarning()
    {
        var html = Render(new FailingSource());

        Assert.Contains("This information could not be read: access denied", html, StringComparison.Ordinal);
        Assert.Contains("Items to check: 2", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_EveryRowIsOnItsOwnTableRow()
    {
        var html = Render(new SampleSource());

        Assert.Equal(7, CountOf(html, "<section class=\"panel"));
        Assert.Equal(CountOf(html, "<tr"), CountOf(html, "</tr>"));
    }

    private static int CountOf(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
