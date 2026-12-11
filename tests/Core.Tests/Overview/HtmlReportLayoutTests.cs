using System.Globalization;
using System.Text.RegularExpressions;
using Vetrino.Core.Events;
using Vetrino.Core.Overview;
using Vetrino.Core.Overview.Report;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Tests.Events;

namespace Vetrino.Core.Tests.Overview;

/// <summary>The shape of the page: header, cards, tables, the two themes and the printed page.</summary>
public partial class HtmlReportLayoutTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static PcOverview Overview(SampleSource? source = null) => OverviewCollector.Collect(source ?? new SampleSource());

    private static string Render(SampleSource? source = null, EventDiagnosis? events = null, IReadOnlyList<RunReport>? actions = null) =>
        HtmlReport.Render(Overview(source), English, events, actions);

    [Fact]
    public void Header_ShowsTheComputerAndWhatItIs()
    {
        var html = Render();

        Assert.Contains("<h1>OFFICE-PC</h1>", html, StringComparison.Ordinal);
        Assert.Contains("<p class=\"sub\">Dell Inc. Latitude 5540 ", html, StringComparison.Ordinal);
        Assert.Contains(" WORKGROUP</p>", html, StringComparison.Ordinal);
        Assert.Contains("Created by Vetrino", html, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(html, "<h1>"));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(4, 4)]
    [InlineData(6, 3)]
    [InlineData(8, 4)]
    [InlineData(9, 3)]
    [InlineData(10, 5)]
    [InlineData(12, 4)]
    public void Cards_FillEveryRowOfTheGrid(int tiles, int columns)
    {
        Assert.Equal(columns, ReportWriter.CardColumns(tiles));
    }

    [Fact]
    public void Cards_ShowTheDashboardTilesWithTheirBars()
    {
        var html = Render(new SampleSource
        {
            Volumes = [new Volume(@"C:\", "System", "NTFS", 1000, 50)],
            RestartPending = true,
        });

        Assert.Contains("<div class=\"card-label\">Computer</div>", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"cards\" style=\"--cols: ", html, StringComparison.Ordinal);

        // The system disk is nearly full: a card that needs attention, with a bar and the words, not only the colour.
        var disk = CardOf(html, "System disk (C:)");
        Assert.Contains("class=\"card warn\"", disk, StringComparison.Ordinal);
        Assert.Contains("<span class=\"sr\">Needs attention. </span>", disk, StringComparison.Ordinal);
        Assert.Contains("<span class=\"meter\" aria-hidden=\"true\"><span style=\"width: 95%\"></span></span>", disk, StringComparison.Ordinal);
    }

    [Fact]
    public void Disks_AreTwoTablesWithColumnHeaders()
    {
        var html = Render(new SampleSource
        {
            Volumes = [new Volume(@"C:\", "System", "NTFS", 1000, 50), new Volume(@"D:\", "Data", "NTFS", 1000, 900)],
        });

        Assert.Contains(">Physical disks</h3>", html, StringComparison.Ordinal);
        Assert.Contains(">Volumes</h3>", html, StringComparison.Ordinal);
        Assert.Contains("<th scope=\"col\">Model</th>", html, StringComparison.Ordinal);
        Assert.Contains("<th scope=\"col\" class=\"num\">Free</th>", html, StringComparison.Ordinal);
        Assert.Contains("Samsung SSD 980", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"sr\">OK. </span>", RowOf(html, "Samsung SSD 980"), StringComparison.Ordinal);

        // C: has less than a tenth free, D: does not.
        var low = RowOf(html, "C:\\");
        Assert.StartsWith("<tr class=\"warn\">", low, StringComparison.Ordinal);
        Assert.Contains("<span class=\"sr\">Needs attention. </span>", low, StringComparison.Ordinal);
        Assert.Contains("width: 95%", low, StringComparison.Ordinal);
        var fine = RowOf(html, "D:\\");
        Assert.StartsWith("<tr>", fine, StringComparison.Ordinal);
        Assert.DoesNotContain("Needs attention", fine, StringComparison.Ordinal);
    }

    [Fact]
    public void Disks_ThatCouldNotBeRead_KeepTheReasonInThePlainRows()
    {
        var html = HtmlReport.Render(OverviewCollector.Collect(new FailingSource()), English);

        Assert.Contains("This information could not be read: access denied", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Network_HasOneBlockPerAdapter_WithTheVirtualOnesUnderTheirOwnHeading()
    {
        var wifi = new NetworkAdapterInfo("Wi-Fi", "Intel AX211", "3C-58-C2-1A-9B-07", ["192.168.1.24"], "192.168.1.1", ["1.1.1.1"], true, 866_700_000);
        var lan = new NetworkAdapterInfo("Ethernet", "Realtek", "AA-BB-CC-00-11-22", ["10.0.0.5"], null, [], false, 1_000_000_000);
        var vm = new NetworkAdapterInfo("VMware Network Adapter VMnet1", "VMware Virtual Ethernet Adapter", "00-50-56-C0-00-01", ["192.168.182.1"], null, [], true, 100_000_000);

        var html = Render(new SampleSource { Network = new NetworkInfo([wifi, lan, vm]) });

        Assert.Equal(3, Regex.Matches(html, "<div class=\"group( main)?\">").Count);
        Assert.Contains("<div class=\"group main\">", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"badge\">Main connection</span>", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"group-value\">192.168.1.24</div>", html, StringComparison.Ordinal);
        Assert.Contains("<dt>Default gateway</dt><dd>192.168.1.1</dd>", html, StringComparison.Ordinal);
        Assert.Contains("Virtual adapters (1)", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Startup_IsATableWithTheStateOfEachItem()
    {
        var html = Render();

        Assert.Contains("<th scope=\"col\">Command</th>", html, StringComparison.Ordinal);
        var row = RowOf(html, "Teams");
        Assert.Contains("<td>Enabled</td>", row, StringComparison.Ordinal);
        Assert.Contains("<td class=\"code\">C:\\Teams\\Teams.exe --background</td>", row, StringComparison.Ordinal);
    }

    [Fact]
    public void RepeatedErrors_AreATableWhenThereAreSome()
    {
        var diagnosis = EventAnalyzer.Analyze(
            EventSamples.Read(
                EventSamples.At("<b>Vendor</b>", 5, 1, message: "first"),
                EventSamples.At("<b>Vendor</b>", 5, 2),
                EventSamples.At("<b>Vendor</b>", 5, 3)),
            EventSamples.Now,
            30);

        var html = Render(events: diagnosis);

        Assert.Contains("<th scope=\"col\" class=\"num\">Event ID</th>", html, StringComparison.Ordinal);
        Assert.Contains("<th scope=\"col\">Last seen</th>", html, StringComparison.Ordinal);
        Assert.Contains("<td>&lt;b&gt;Vendor&lt;/b&gt;</td>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Actions_AreATableWithTheResultOfEachChange()
    {
        var run = new RunReport(
            "Reset the network stack",
            ExecutionMode.Apply,
            [
                new ChangeResult(ChangeKind.RunCommand, "ipconfig.exe /flushdns", ChangeOutcome.Applied, "Done"),
                new ChangeResult(ChangeKind.RunCommand, "netsh.exe winsock reset", ChangeOutcome.Failed, "Access denied <b>"),
            ]);

        var html = Render(actions: [run]);

        Assert.Contains("<th scope=\"col\">Result</th>", html, StringComparison.Ordinal);
        var applied = RowOf(html, "ipconfig.exe /flushdns");
        Assert.StartsWith("<tr>", applied, StringComparison.Ordinal);
        Assert.Contains("<span class=\"sr\">OK. </span>", applied, StringComparison.Ordinal);
        var failed = RowOf(html, "netsh.exe winsock reset");
        Assert.StartsWith("<tr class=\"warn\">", failed, StringComparison.Ordinal);
        Assert.Contains("Access denied &lt;b&gt;", failed, StringComparison.Ordinal);
        Assert.Contains("<span class=\"chip\">1 to check</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ARunWithNothingToDo_IsStillShownAsRows()
    {
        var html = Render(actions: [new RunReport("Reset the network stack", ExecutionMode.Apply, [])]);

        Assert.Contains("There is nothing to do.", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Details_AreIndentedUnderTheirRow()
    {
        var diagnosis = EventAnalyzer.Analyze(
            EventSamples.Read(EventSamples.BlueScreen("0x000000d1")),
            EventSamples.Now,
            30);

        var html = Render(events: diagnosis);

        Assert.Contains("<tr class=\"detail\">", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ShortSections_ShareARow_AndTheRestTakeTheWholeWidth()
    {
        var parts = new ReportComposer(English).Compose(Overview(), null, null).Parts;

        Assert.Equal(
            [
                ("Computer", false),
                ("Windows", false),
                ("Hardware", false),
                ("Memory", false),
                ("Disks", true),
                ("Security", true),
                ("Startup", true),
            ],
            parts.Select(p => (p.Title, p.Wide)));
    }

    [Fact]
    public void ALoneShortSection_TakesTheWholeWidthSoNoCellStaysEmpty()
    {
        var parts = new ReportComposer(English).Compose(Overview(new SampleSource { RestartPending = false }), null, null).Parts;

        // Computer and Windows are a pair, Hardware and Memory are a pair; nothing is left alone in a half row.
        Assert.Equal(0, parts.Where(p => !p.Wide).Count() % 2);
    }

    [Fact]
    public void ThePageHasBothThemesASwitchAndAPrintStyle()
    {
        var html = Render();

        Assert.Contains("@media (prefers-color-scheme: dark)", html, StringComparison.Ordinal);
        Assert.Contains("<input type=\"checkbox\" id=\"theme\" class=\"sr\"><label for=\"theme\" class=\"theme-switch\">Light / dark</label>", html, StringComparison.Ordinal);
        Assert.Contains(":root:has(#theme:checked)", html, StringComparison.Ordinal);
        Assert.Contains("@media print", html, StringComparison.Ordinal);
        Assert.Contains("@page", html, StringComparison.Ordinal);
        Assert.Contains("<meta name=\"color-scheme\" content=\"light dark\">", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Landmarks_AndLabels_PointToRealElements()
    {
        var diagnosis = EventAnalyzer.Analyze(EventSamples.Read(EventSamples.BlueScreen("0x000000d1")), EventSamples.Now, 30);
        var html = Render(events: diagnosis);

        Assert.Contains("<main>", html, StringComparison.Ordinal);
        Assert.Contains("<header class=\"masthead\">", html, StringComparison.Ordinal);
        Assert.Contains("<footer>", html, StringComparison.Ordinal);

        var ids = IdAttribute().Matches(html).Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        foreach (Match reference in LabelledBy().Matches(html))
        {
            Assert.Contains(reference.Groups[1].Value, ids);
        }
    }

    [Fact]
    public void Tables_HaveHeaderCellsForColumnsAndRows()
    {
        var html = Render();

        foreach (Match table in Regex.Matches(html, "<table[^>]*>.*?</table>", RegexOptions.Singleline))
        {
            Assert.Contains("scope=\"", table.Value, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheTextOnTheBackgroundsHasEnoughContrast_InBothThemes()
    {
        foreach (var (name, tokens) in new[] { ("light", ReportStyle.LightColours), ("dark", ReportStyle.DarkColours) })
        {
            var colours = Tokens(tokens);

            // Normal text is at least 4.5:1 on every surface it is drawn on (WCAG 2.2, 1.4.3).
            foreach (var (text, background) in new[]
            {
                ("text", "bg"), ("text", "card"), ("text", "head"), ("text", "warn-bg"),
                ("muted", "bg"), ("muted", "card"), ("muted", "head"), ("muted", "warn-bg"),
                ("accent", "bg"), ("accent", "card"),
                ("good", "card"), ("good", "warn-bg"),
                ("warn", "bg"), ("warn", "card"), ("warn", "warn-bg"),
            })
            {
                var ratio = Contrast(colours[text], colours[background]);
                Assert.True(ratio >= 4.5, $"{name}: {text} on {background} is {ratio:0.00}:1");
            }

            // The bars are not text: 3:1 against their track is enough (1.4.11).
            foreach (var bar in new[] { "accent", "warn" })
            {
                var ratio = Contrast(colours[bar], colours["track"]);
                Assert.True(ratio >= 3.0, $"{name}: {bar} bar on its track is {ratio:0.00}:1");
            }
        }
    }

    // The card whose label is "label", from its opening tag to the next card.
    private static string CardOf(string html, string label)
    {
        var labelAt = html.IndexOf($">{label}</div>", StringComparison.Ordinal);
        Assert.True(labelAt >= 0, $"'{label}' is not a card of the report");
        var starts = CardStart().Matches(html).Select(m => m.Index).ToList();
        var start = starts.Last(i => i < labelAt);
        var end = starts.FirstOrDefault(i => i > start, html.Length);
        return html[start..end];
    }

    // The table row that has a cell with exactly this text, from <tr to </tr>.
    private static string RowOf(string html, string text)
    {
        var at = html.IndexOf($">{text}</td>", StringComparison.Ordinal);
        Assert.True(at >= 0, $"'{text}' is not in a cell of the report");
        var start = html.LastIndexOf("<tr", at, StringComparison.Ordinal);
        return html[start..(html.IndexOf("</tr>", at, StringComparison.Ordinal) + "</tr>".Length)];
    }

    private static Dictionary<string, string> Tokens(string css) =>
        ColourToken().Matches(css).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);

    private static double Contrast(string first, string second)
    {
        var a = Luminance(first);
        var b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(string hex)
    {
        static double Channel(string pair)
        {
            var value = int.Parse(pair, NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(hex[1..3])) + (0.7152 * Channel(hex[3..5])) + (0.0722 * Channel(hex[5..7]));
    }

    [GeneratedRegex(@"--([a-z-]+):\s*(#[0-9A-Fa-f]{6})")]
    private static partial Regex ColourToken();

    [GeneratedRegex("<div class=\"card( [a-z]+)?\">")]
    private static partial Regex CardStart();

    [GeneratedRegex("\\sid=\"([^\"]+)\"")]
    private static partial Regex IdAttribute();

    [GeneratedRegex("aria-labelledby=\"([^\"]+)\"")]
    private static partial Regex LabelledBy();
}
