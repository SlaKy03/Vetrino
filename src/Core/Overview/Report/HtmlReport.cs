using System.Globalization;
using System.Net;
using System.Text;
using Vetrino.Core.Events;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Overview.Report;

/// <summary>
/// Builds the HTML report: one self-contained file, with its style inside, no scripts
/// and nothing loaded from the internet, so it can be attached to a ticket as it is.
/// </summary>
public static class HtmlReport
{
    private const string Style = """
        :root { color-scheme: light dark; }
        body { font-family: "Segoe UI", system-ui, sans-serif; margin: 0; background: #f4f5f7; color: #1d2330; }
        main, header, footer { max-width: 56rem; margin: 0 auto; padding: 0 1.25rem; }
        header { padding-top: 1.5rem; }
        h1 { margin: 0 0 .25rem; font-size: 1.6rem; }
        h2 { font-size: 1.1rem; margin: 0; padding: .6rem 1rem; background: #e3e7ee; border-radius: .5rem .5rem 0 0; }
        .meta, footer { color: #5b6475; font-size: .85rem; }
        section { margin: 1.25rem 0; background: #fff; border-radius: .5rem; box-shadow: 0 1px 2px rgba(0,0,0,.12); }
        table { width: 100%; border-collapse: collapse; }
        th, td { text-align: left; vertical-align: top; padding: .4rem 1rem; border-top: 1px solid #e6e9ef; }
        th { width: 30%; font-weight: 600; }
        td { overflow-wrap: anywhere; }
        .good td { color: #176b2c; }
        .warn td, .warn th { background: #fff4d6; }
        .warn td { color: #7a4b00; }
        .sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
        .mark { display: inline-block; width: 1.2em; font-weight: 700; }
        .attention { background: #fff4d6; border-left: .35rem solid #d98e00; padding: .75rem 1rem; border-radius: .5rem; margin-top: 1rem; }
        .attention ul { margin: .4rem 0 0; padding-left: 1.2rem; }
        footer { padding-bottom: 2rem; }
        @media (prefers-color-scheme: dark) {
          body { background: #14171d; color: #e6e9ef; }
          section { background: #1d222b; }
          h2 { background: #2a313d; }
          th, td { border-top-color: #2f3744; }
          .meta, footer { color: #9aa4b5; }
          .good td { color: #6fd08a; }
          .warn td, .warn th { background: #3a2f12; }
          .warn td { color: #f0c36a; }
          .attention { background: #3a2f12; }
        }
        @media print { body { background: #fff; } section { box-shadow: none; border: 1px solid #ccc; break-inside: avoid; } }
        """;

    /// <param name="overview">What was found about the PC.</param>
    /// <param name="culture">Language of the report (current UI culture by default).</param>
    /// <param name="events">The event log diagnosis; when given, its sections follow the overview.</param>
    /// <param name="actions">Runs of repairs and other actions, shown last as what was done on this PC.</param>
    public static string Render(PcOverview overview, CultureInfo? culture = null, EventDiagnosis? events = null, IReadOnlyList<RunReport>? actions = null)
    {
        ArgumentNullException.ThrowIfNull(overview);
        culture ??= CultureInfo.CurrentUICulture;

        var sections = new OverviewViewBuilder(culture).Build(overview).ToList();
        if (events is not null)
        {
            sections.AddRange(new EventsViewBuilder(culture).Build(events));
        }

        if (actions is { Count: > 0 })
        {
            sections.AddRange(new RepairsViewBuilder(culture).Build(actions));
        }

        var computerName = overview.Computer?.Name ?? Environment.MachineName;
        var title = string.Format(culture, Text.Get(TextKeys.ReportTitle, culture), computerName);
        var generated = string.Format(culture, Text.Get(TextKeys.ReportGenerated, culture), AppInfo.Version, overview.CollectedAt.ToString("f", culture));

        var html = new StringBuilder();
        html.Append("<!DOCTYPE html>\n<html lang=\"").Append(Encode(LanguageTag(culture))).Append("\">\n<head>\n");
        html.Append("<meta charset=\"utf-8\">\n");
        html.Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'\">\n");
        html.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        html.Append("<title>").Append(Encode(title)).Append("</title>\n<style>\n").Append(Style).Append("\n</style>\n</head>\n<body>\n");
        html.Append("<header>\n<h1>").Append(Encode(title)).Append("</h1>\n<p class=\"meta\">").Append(Encode(generated)).Append("</p>\n");
        AppendAttention(html, sections, culture);
        html.Append("</header>\n<main>\n");

        foreach (var section in sections)
        {
            AppendSection(html, section, culture);
        }

        html.Append("</main>\n<footer>\n<p>").Append(Encode(Text.Get(TextKeys.ReportFooter, culture))).Append("</p>\n</footer>\n</body>\n</html>\n");
        return html.ToString();
    }

    private static void AppendAttention(StringBuilder html, IReadOnlyList<ViewSection> sections, CultureInfo culture)
    {
        var warnings = sections
            .SelectMany(s => s.Rows.Where(r => r.Level == RowLevel.Warning).Select(r => (Section: s.Title, Row: r)))
            .ToList();

        html.Append("<div class=\"attention\">\n");
        if (warnings.Count == 0)
        {
            html.Append("<strong>").Append(Encode(Text.Get(TextKeys.ReportNothingToCheck, culture))).Append("</strong>\n</div>\n");
            return;
        }

        html.Append("<strong>").Append(Encode(Text.Get(TextKeys.ReportAttention, culture))).Append(": ").Append(warnings.Count.ToString(culture)).Append("</strong>\n<ul>\n");
        foreach (var (section, row) in warnings)
        {
            html.Append("<li>").Append(Encode($"{section} – {row.Label}: {row.Value}")).Append("</li>\n");
        }

        html.Append("</ul>\n</div>\n");
    }

    private static void AppendSection(StringBuilder html, ViewSection section, CultureInfo culture)
    {
        html.Append("<section>\n<h2>").Append(Encode(section.Title)).Append("</h2>\n<table>\n");
        foreach (var row in section.Rows)
        {
            var (css, mark, statusKey) = row.Level switch
            {
                RowLevel.Good => ("good", "✓", TextKeys.ReportStatusGood),
                RowLevel.Warning => ("warn", "!", TextKeys.ReportStatusWarning),
                _ => (string.Empty, string.Empty, string.Empty),
            };

            html.Append(css.Length == 0 ? "<tr>" : $"<tr class=\"{css}\">");
            html.Append("<th scope=\"row\">").Append(Encode(row.Label)).Append("</th><td>");
            if (mark.Length > 0)
            {
                // The mark is only a picture: the status is also written for screen readers.
                html.Append("<span class=\"mark\" aria-hidden=\"true\">").Append(mark).Append("</span>");
                html.Append("<span class=\"sr\">").Append(Encode(Text.Get(statusKey, culture))).Append(". </span>");
            }

            html.Append(Encode(row.Value)).Append("</td></tr>\n");
        }

        html.Append("</table>\n</section>\n");
    }

    private static string LanguageTag(CultureInfo culture) =>
        string.IsNullOrEmpty(culture.Name) ? "en" : culture.Name;

    private static string Encode(string text) => WebUtility.HtmlEncode(text);
}
