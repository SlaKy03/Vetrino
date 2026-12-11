using System.Globalization;
using Vetrino.Core.Events;
using Vetrino.Core.Overview;
using Vetrino.Core.Overview.Report;
using Vetrino.Core.Tests.Overview;

namespace Vetrino.Core.Tests.Events;

public class HtmlReportEventsTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    private static PcOverview Overview() => OverviewCollector.Collect(new SampleSource());

    [Fact]
    public void WithoutEvents_TheReportHasNoDiagnosis()
    {
        var html = HtmlReport.Render(Overview(), English);

        Assert.DoesNotContain("Event log diagnosis", html, StringComparison.Ordinal);
    }

    [Fact]
    public void WithEvents_TheDiagnosisFollowsTheOverview()
    {
        var diagnosis = EventAnalyzer.Analyze(
            EventSamples.Read(EventSamples.BlueScreen("0x000000d1")),
            EventSamples.Now,
            30);

        var html = HtmlReport.Render(Overview(), English, diagnosis);

        Assert.Contains(">Event log diagnosis</h2>", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf(">Security</h2>", StringComparison.Ordinal) < html.IndexOf(">Event log diagnosis</h2>", StringComparison.Ordinal));
        Assert.Contains("DRIVER_IRQL_NOT_LESS_OR_EQUAL", html, StringComparison.Ordinal);
        // The blue screen is listed among the items that need attention at the top.
        Assert.Contains("<strong>Event log diagnosis</strong> – Blue screens (system crashes)", html, StringComparison.Ordinal);
    }

    [Fact]
    public void WithAHealthyDiagnosis_NothingNeedsAttention()
    {
        var diagnosis = EventAnalyzer.Analyze(EventSamples.Read(), EventSamples.Now, 30);

        var html = HtmlReport.Render(Overview(), English, diagnosis);

        Assert.Contains("No known problems", html, StringComparison.Ordinal);
        Assert.Contains("Nothing needs attention.", html, StringComparison.Ordinal);
    }

    [Fact]
    public void EventText_IsHtmlEncoded()
    {
        var diagnosis = EventAnalyzer.Analyze(
            EventSamples.Read(
                EventSamples.At("<b>Vendor</b>", 5, 1, message: "<script>alert(1)</script>"),
                EventSamples.At("<b>Vendor</b>", 5, 2),
                EventSamples.At("<b>Vendor</b>", 5, 3)),
            EventSamples.Now,
            30);

        var html = HtmlReport.Render(Overview(), English, diagnosis);

        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>Vendor", html, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;Vendor&lt;/b&gt;", html, StringComparison.Ordinal);
    }
}
