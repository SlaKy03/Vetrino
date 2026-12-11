using System.Globalization;
using System.Net;
using System.Text;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Overview.Report;

/// <summary>
/// Turns a <see cref="ReportDocument"/> into the HTML file. Everything from the PC is encoded, nothing is loaded from
/// outside and there is no script. A status is never shown by colour alone: it also has a mark and, for screen
/// readers, the same words the window uses.
/// </summary>
internal sealed class ReportWriter(CultureInfo culture)
{
    private readonly StringBuilder _html = new();
    private int _ids;

    public string Write(ReportDocument document)
    {
        _html.Clear();
        _ids = 0;

        _html.Append("<!DOCTYPE html>\n<html lang=\"").Append(Encode(LanguageTag())).Append("\">\n<head>\n");
        _html.Append("<meta charset=\"utf-8\">\n");
        _html.Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'\">\n");
        _html.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        _html.Append("<meta name=\"color-scheme\" content=\"light dark\">\n");
        _html.Append("<title>").Append(Encode(document.WindowTitle)).Append("</title>\n<style>\n").Append(ReportStyle.Css).Append("\n</style>\n</head>\n<body>\n<div class=\"page\">\n");

        Masthead(document);
        _html.Append("<main>\n");
        Banner(document.Warnings);
        Cards(document.Tiles);
        _html.Append("<div class=\"panels\">\n");
        foreach (var part in document.Parts)
        {
            Panel(part);
        }

        _html.Append("</div>\n</main>\n<footer>\n<p>").Append(Encode(T(TextKeys.ReportFooter))).Append("</p>\n</footer>\n</div>\n</body>\n</html>\n");
        return _html.ToString();
    }

    private void Masthead(ReportDocument document)
    {
        _html.Append("<header class=\"masthead\">\n<div>\n<p class=\"eyebrow\">").Append(Encode(document.Heading)).Append("</p>\n");
        _html.Append("<h1>").Append(Encode(document.ComputerName)).Append("</h1>\n");
        if (document.Subtitle is { Length: > 0 } subtitle)
        {
            _html.Append("<p class=\"sub\">").Append(Encode(subtitle)).Append("</p>\n");
        }

        _html.Append("</div>\n<div class=\"stamp\">\n<p>").Append(Encode(document.Generated)).Append("</p>\n");

        // A tick box and its label switch the colours with CSS only: the page has no script.
        _html.Append("<input type=\"checkbox\" id=\"theme\" class=\"sr\"><label for=\"theme\" class=\"theme-switch\">")
            .Append(Encode(T(TextKeys.ReportThemeSwitch))).Append("</label>\n</div>\n</header>\n");
    }

    private void Banner(IReadOnlyList<ReportWarning> warnings)
    {
        if (warnings.Count == 0)
        {
            _html.Append("<section class=\"banner good\" aria-labelledby=\"attention\">\n<h2 id=\"attention\">");
            _html.Append("<span class=\"mark\" aria-hidden=\"true\">✓</span>").Append(Encode(T(TextKeys.ReportNothingToCheck))).Append("</h2>\n</section>\n");
            return;
        }

        _html.Append("<section class=\"banner warn\" aria-labelledby=\"attention\">\n<h2 id=\"attention\">");
        _html.Append("<span class=\"mark\" aria-hidden=\"true\">!</span>")
            .Append(Encode(T(TextKeys.ReportAttention))).Append(": ").Append(warnings.Count.ToString(culture)).Append("</h2>\n<ul>\n");
        foreach (var warning in warnings)
        {
            _html.Append("<li><strong>").Append(Encode(warning.Section)).Append("</strong> – ")
                .Append(Encode($"{warning.Label}: {warning.Value}")).Append("</li>\n");
        }

        _html.Append("</ul>\n</section>\n");
    }

    private void Cards(IReadOnlyList<DashboardTile> tiles)
    {
        if (tiles.Count == 0)
        {
            return;
        }

        _html.Append("<section aria-labelledby=\"glance\">\n<h2 id=\"glance\" class=\"sr\">").Append(Encode(T(TextKeys.ReportSummary))).Append("</h2>\n");
        _html.Append("<div class=\"cards\" style=\"--cols: ").Append(CardColumns(tiles.Count).ToString(CultureInfo.InvariantCulture)).Append("\">\n");
        foreach (var tile in tiles)
        {
            var css = tile.Level switch { RowLevel.Good => " good", RowLevel.Warning => " warn", _ => string.Empty };
            _html.Append("<div class=\"card").Append(css).Append("\">\n<div class=\"card-label\">").Append(Encode(tile.Title)).Append("</div>\n");
            _html.Append("<div class=\"card-value\">");
            Marker(tile.Level);
            _html.Append(Encode(tile.Value)).Append("</div>\n");
            if (!string.IsNullOrWhiteSpace(tile.Detail))
            {
                _html.Append("<div class=\"card-sub\">").Append(Encode(tile.Detail)).Append("</div>\n");
            }

            if (tile.Fraction is { } fraction)
            {
                _html.Append("<span class=\"meter\" aria-hidden=\"true\"><span style=\"width: ").Append(Percent(fraction)).Append("%\"></span></span>\n");
            }

            _html.Append("</div>\n");
        }

        _html.Append("</div>\n</section>\n");
    }

    /// <summary>Columns of the grid of cards: as many as make every row full, so the grid is symmetric.</summary>
    internal static int CardColumns(int count) => count switch
    {
        <= 0 => 1,
        <= 4 => count,
        _ when count % 4 == 0 => 4,
        _ when count % 3 == 0 => 3,
        _ when count % 5 == 0 => 5,
        _ => 4,
    };

    private void Panel(ReportPart part)
    {
        var id = NextId();
        _html.Append(part.Wide ? "<section class=\"panel wide\" aria-labelledby=\"" : "<section class=\"panel\" aria-labelledby=\"").Append(id).Append("\">\n<div class=\"panel-head\"><h2 id=\"").Append(id).Append("\">")
            .Append(Encode(part.Title)).Append("</h2>");
        if (part.Attention > 0)
        {
            _html.Append("<span class=\"chip\">").Append(Encode(string.Format(culture, T(TextKeys.ReportSectionAttention), part.Attention))).Append("</span>");
        }

        _html.Append("</div>\n");

        foreach (var block in part.Blocks)
        {
            switch (block)
            {
                case RowsBlock rows:
                    Rows(rows, id);
                    break;
                case TableBlock table:
                    Table(table, id);
                    break;
                case GroupsBlock groups:
                    Groups(groups);
                    break;
            }
        }

        _html.Append("</section>\n");
    }

    private void Rows(RowsBlock block, string headingId)
    {
        _html.Append("<div class=\"box\">\n<table class=\"kv\" aria-labelledby=\"").Append(headingId).Append("\">\n<tbody>\n");
        foreach (var row in block.Rows)
        {
            var classes = new List<string>();
            if (row.Level == RowLevel.Good)
            {
                classes.Add("good");
            }
            else if (row.Level == RowLevel.Warning)
            {
                classes.Add("warn");
            }

            if (row.IsDetail)
            {
                classes.Add("detail");
            }

            _html.Append(classes.Count == 0 ? "<tr>" : $"<tr class=\"{string.Join(' ', classes)}\">");
            _html.Append("<th scope=\"row\">").Append(Encode(row.Label)).Append("</th><td>");
            Marker(row.Level);
            _html.Append(Encode(row.Value)).Append("</td></tr>\n");
        }

        _html.Append("</tbody>\n</table>\n</div>\n");
    }

    private void Groups(GroupsBlock block)
    {
        GroupGrid(block.Open);
        if (block.Folded.Count > 0)
        {
            // The window folds these away; on paper and in a ticket they are written out, under their own heading.
            _html.Append("<h3>").Append(Encode(block.FoldedTitle ?? string.Empty)).Append("</h3>\n");
            GroupGrid(block.Folded);
        }
    }

    private void GroupGrid(IReadOnlyList<ViewGroup> groups)
    {
        var columns = groups.Count switch { 1 => 1, _ when groups.Count % 3 == 0 => 3, _ => 2 };
        _html.Append("<div class=\"groups\" style=\"--cols: ").Append(columns.ToString(CultureInfo.InvariantCulture)).Append("\">\n");
        foreach (var group in groups)
        {
            _html.Append(group.Badge is null ? "<div class=\"group\">\n" : "<div class=\"group main\">\n");
            _html.Append("<div class=\"group-head\"><strong>").Append(Encode(group.Title)).Append("</strong>");
            if (group.Badge is { Length: > 0 } badge)
            {
                _html.Append("<span class=\"badge\">").Append(Encode(badge)).Append("</span>");
            }

            _html.Append("</div>\n<div class=\"group-value\">").Append(Encode(group.Value)).Append("</div>\n");
            var quiet = new List<string>();
            if (!string.IsNullOrWhiteSpace(group.Detail))
            {
                quiet.Add(group.Detail);
            }

            quiet.AddRange(group.Rows.Where(r => r.IsDetail).Select(r => $"{r.Label}: {r.Value}"));
            if (quiet.Count > 0)
            {
                _html.Append("<div class=\"group-sub\">").Append(Encode(string.Join(" · ", quiet))).Append("</div>\n");
            }

            _html.Append("<dl>\n");
            foreach (var row in group.Rows.Where(r => !r.IsDetail))
            {
                _html.Append("<dt>").Append(Encode(row.Label)).Append("</dt><dd>");
                Marker(row.Level);
                _html.Append(Encode(row.Value)).Append("</dd>\n");
            }

            _html.Append("</dl>\n</div>\n");
        }

        _html.Append("</div>\n");
    }

    private void Table(TableBlock block, string headingId)
    {
        var labelId = headingId;
        if (!string.IsNullOrEmpty(block.Caption))
        {
            labelId = NextId();
            _html.Append("<h3 id=\"").Append(labelId).Append("\">").Append(Encode(block.Caption)).Append("</h3>\n");
        }

        // The box scrolls sideways on a narrow screen, so it can be reached with the keyboard.
        _html.Append("<div class=\"box\" role=\"region\" tabindex=\"0\" aria-labelledby=\"").Append(labelId).Append("\">\n<table aria-labelledby=\"").Append(labelId).Append("\">\n<thead>\n<tr>");
        foreach (var column in block.Columns)
        {
            _html.Append(column.Numeric ? "<th scope=\"col\" class=\"num\">" : "<th scope=\"col\">").Append(Encode(column.Title)).Append("</th>");
        }

        _html.Append("</tr>\n</thead>\n<tbody>\n");
        foreach (var row in block.Rows)
        {
            _html.Append(row.Any(c => c.Level == RowLevel.Warning) ? "<tr class=\"warn\">" : "<tr>");
            foreach (var cell in row)
            {
                Cell(cell);
            }

            _html.Append("</tr>\n");
        }

        _html.Append("</tbody>\n</table>\n</div>\n");
    }

    private void Cell(ReportCell cell)
    {
        var classes = new List<string>();
        if (cell.Kind == ReportCellKind.Number)
        {
            classes.Add("num");
        }
        else if (cell.Kind == ReportCellKind.Code)
        {
            classes.Add("code");
        }
        else if (cell.Kind == ReportCellKind.Usage)
        {
            classes.Add("num");
        }

        if (cell.Level == RowLevel.Good)
        {
            classes.Add("good");
        }
        else if (cell.Level == RowLevel.Warning)
        {
            classes.Add("warn");
        }

        _html.Append(classes.Count == 0 ? "<td>" : $"<td class=\"{string.Join(' ', classes)}\">");
        if (cell.Kind == ReportCellKind.Usage && cell.Fraction is { } fraction)
        {
            _html.Append("<div class=\"usage\"><span class=\"meter\" aria-hidden=\"true\"><span style=\"width: ").Append(Percent(fraction)).Append("%\"></span></span><span>");
            Marker(cell.Level);
            _html.Append(Encode(cell.Text)).Append("</span></div>");
        }
        else
        {
            Marker(cell.Level);
            _html.Append(Encode(cell.Text));
        }

        _html.Append("</td>");
    }

    // The mark is only a picture: the status is also written for screen readers.
    private void Marker(RowLevel level)
    {
        var (mark, key) = level switch
        {
            RowLevel.Good => ("✓", TextKeys.ReportStatusGood),
            RowLevel.Warning => ("!", TextKeys.ReportStatusWarning),
            _ => (string.Empty, string.Empty),
        };

        if (mark.Length == 0)
        {
            return;
        }

        _html.Append("<span class=\"mark\" aria-hidden=\"true\">").Append(mark).Append("</span>");
        _html.Append("<span class=\"sr\">").Append(Encode(T(key))).Append(". </span>");
    }

    private static string Percent(double fraction) =>
        Math.Round(Math.Clamp(fraction, 0, 1) * 100, 1).ToString("0.#", CultureInfo.InvariantCulture);

    private string NextId() => $"s{++_ids}";

    private string T(string key) => Text.Get(key, culture);

    private string LanguageTag() => string.IsNullOrEmpty(culture.Name) ? "en" : culture.Name;

    private static string Encode(string text) => WebUtility.HtmlEncode(text);
}
