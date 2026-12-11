using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;

namespace Vetrino.App.Views;

/// <summary>
/// Draws result sections: a summary line on top, then one card per section. Short sections with short
/// values are a two-column table; sections with long texts (paths, messages) are a list with the main
/// text on the first line and the detail below it, kept to one line. Long sections fold away.
/// </summary>
internal static class SectionCards
{
    private const int CollapseFrom = 12;
    private const int ExpandedLimit = 80;
    private const int LabelChars = 70;
    private const int ValueChars = 100;

    public static void Fill(Panel panel, IReadOnlyList<ViewSection> sections, bool summary = true)
    {
        panel.Children.Clear();
        if (summary && sections.Count > 0)
        {
            panel.Children.Add(BuildSummary(sections));
        }

        for (var i = 0; i < sections.Count; i++)
        {
            panel.Children.Add(BuildSection(sections[i], first: i == 0));
        }
    }

    private static (int Good, int Warning) Count(IEnumerable<ViewRow> rows)
    {
        var good = 0;
        var warning = 0;
        foreach (var row in rows)
        {
            if (row.Level == RowLevel.Good)
            {
                good++;
            }
            else if (row.Level == RowLevel.Warning)
            {
                warning++;
            }
        }

        return (good, warning);
    }

    /// <summary>The chips with how many rows need attention, are fine and are there in all.</summary>
    internal static UIElement BuildSummary(IReadOnlyList<ViewSection> sections)
    {
        var rows = sections.SelectMany(s => s.Rows).ToList();
        var (good, warning) = Count(rows);

        var panel = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        AutomationProperties.SetName(panel, SummaryText(rows.Count, good, warning));

        if (warning > 0)
        {
            panel.Children.Add(Chip(RowLevel.Warning, Text.Format(TextKeys.SummaryAttention, warning)));
        }

        if (good > 0)
        {
            panel.Children.Add(Chip(RowLevel.Good, Text.Format(TextKeys.SummaryFine, good)));
        }

        panel.Children.Add(Chip(RowLevel.Normal, Text.Format(TextKeys.SummaryItems, rows.Count)));
        return panel;
    }

    private static string SummaryText(int rows, int good, int warning) =>
        $"{Text.Format(TextKeys.SummaryAttention, warning)}, {Text.Format(TextKeys.SummaryFine, good)}, {Text.Format(TextKeys.SummaryItems, rows)}";

    private static Border Chip(RowLevel level, string text)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        if (level != RowLevel.Normal)
        {
            var mark = CreateMark(level, 16);
            mark.Margin = new Thickness(0, 0, 8, 0);
            mark.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(mark);
        }

        var label = new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(TextBlock.ForegroundProperty, level == RowLevel.Warning ? "WarningBrush" : "TextBrush");
        line.Children.Add(label);

        return new Border
        {
            Style = Res("Card"),
            Padding = new Thickness(12, 6, 14, 6),
            CornerRadius = new CornerRadius(16),
            Margin = new Thickness(0, 0, 8, 0),
            Child = line,
        };
    }

    private static UIElement BuildSection(ViewSection section, bool first)
    {
        // A section made of blocks (one per network adapter) draws them in place of the rows.
        if (section.Groups.Count > 0 || section.FoldedGroups.Count > 0)
        {
            return GroupCards.Build(section);
        }

        var table = IsTable(section);
        var (good, warning) = Count(section.Rows);
        var card = new Border { Style = Res("Card"), Margin = new Thickness(0, 0, 0, 12) };

        if (section.Rows.Count < CollapseFrom)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = section.Title,
                Style = Res("CardTitle"),
                Margin = new Thickness(0, 0, 0, 10),
            });
            stack.Children.Add(BuildRows(section, table));
            card.Child = stack;
            return card;
        }

        // A long section folds away: the header says how much is inside and how much needs attention.
        var headerText = warning > 0
            ? Text.Format(TextKeys.SectionHeaderAttention, section.Title, section.Rows.Count, warning)
            : Text.Format(TextKeys.SectionHeader, section.Title, section.Rows.Count);
        var header = new TextBlock { TextWrapping = TextWrapping.Wrap };
        header.Inlines.Add(new System.Windows.Documents.Run(section.Title) { FontSize = 16, FontWeight = FontWeights.SemiBold });
        var rest = headerText.StartsWith(section.Title, StringComparison.Ordinal)
            ? headerText[section.Title.Length..].TrimStart()
            : headerText;
        var detail = new System.Windows.Documents.Run("  " + rest) { FontSize = 13 };
        detail.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, warning > 0 ? "WarningBrush" : "MutedTextBrush");
        header.Inlines.Add(detail);
        header.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

        var expander = new Expander { Style = Res("SectionExpander"), Header = header };
        AutomationProperties.SetName(expander, headerText);

        // Rows are only built when the section is opened: a run of hundreds of files costs nothing until then.
        expander.Expanded += (_, _) => expander.Content ??= WithTopMargin(BuildRows(section, table));
        expander.IsExpanded = section.Rows.Count <= ExpandedLimit && (warning > 0 || first);
        card.Child = expander;
        return card;
    }

    private static UIElement WithTopMargin(UIElement element)
    {
        ((FrameworkElement)element).Margin = new Thickness(0, 10, 0, 0);
        return element;
    }

    // A table keeps labels and values in two aligned columns: only for short texts.
    private static bool IsTable(ViewSection section) =>
        section.Rows.All(r => !r.IsDetail && r.Label.Length <= 40 && r.Value.Length <= ValueChars);

    private static UIElement BuildRows(ViewSection section, bool table) =>
        table ? BuildTable(section) : BuildList(section);

    private static Grid BuildTable(ViewSection section)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (var i = 0; i < section.Rows.Count; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var row = section.Rows[i];
            AddToGrid(grid, CreateMarkOrNull(row.Level), i, 0);
            AddToGrid(grid, Cell(row.Label, "MutedTextBrush", FontWeights.SemiBold), i, 1);
            AddToGrid(grid, Cell(row.Value, row.Level == RowLevel.Warning ? "WarningBrush" : "TextBrush", FontWeights.Normal), i, 2);
        }

        return grid;
    }

    private static StackPanel BuildList(ViewSection section)
    {
        var list = new StackPanel();
        var firstRow = true;
        foreach (var row in section.Rows)
        {
            list.Children.Add(row.IsDetail ? DetailRow(row) : MainRow(row, firstRow));
            firstRow = false;
        }

        return list;
    }

    // Main text on the first line, detail below it. A warning keeps its full text; the rest stays on one line.
    private static UIElement MainRow(ViewRow row, bool first)
    {
        var grid = new Grid { Margin = new Thickness(0, first ? 0 : 2, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var text = new StackPanel { Margin = new Thickness(0, 6, 0, 6) };
        text.Children.Add(OneLine(row.Label, LabelChars, "TextBrush", FontWeights.SemiBold));

        if (row.Value.Length > 0)
        {
            if (row.Level == RowLevel.Warning)
            {
                var detail = Cell(row.Value, "WarningBrush", FontWeights.Normal);
                detail.Margin = new Thickness(0, 2, 0, 0);
                text.Children.Add(detail);
            }
            else
            {
                var detail = OneLine(row.Value, ValueChars, "MutedTextBrush", FontWeights.Normal);
                detail.Margin = new Thickness(0, 2, 0, 0);
                text.Children.Add(detail);
            }
        }

        var mark = CreateMarkOrNull(row.Level);
        if (mark is not null)
        {
            mark.Margin = new Thickness(0, 6, 0, 0);
            AddToGrid(grid, mark, 0, 0);
        }

        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        var border = new Border { BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0), Child = grid };
        border.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
        return border;
    }

    // One small line belonging to the row above: name on the left, figures on the right.
    private static UIElement DetailRow(ViewRow row)
    {
        var grid = new Grid { Margin = new Thickness(28, 0, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var label = OneLine(row.Label, LabelChars, "MutedTextBrush", FontWeights.Normal);
        label.FontSize = 13;
        label.Margin = new Thickness(0, 2, 12, 2);
        var value = OneLine(row.Value, ValueChars, "MutedTextBrush", FontWeights.Normal);
        value.FontSize = 13;
        value.Margin = new Thickness(0, 2, 0, 2);
        value.HorizontalAlignment = HorizontalAlignment.Right;

        grid.Children.Add(label);
        Grid.SetColumn(value, 1);
        grid.Children.Add(value);
        return grid;
    }

    private static TextBlock OneLine(string text, int max, string brushKey, FontWeight weight)
    {
        var shown = DisplayText.Shorten(text, max);
        var block = new TextBlock
        {
            Text = shown,
            FontWeight = weight,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
        };

        // The full text stays available as a tooltip; a screen reader gets it through the name.
        if (shown != text)
        {
            AutomationProperties.SetName(block, text);
        }

        if (shown != text || text.Length > 50)
        {
            block.ToolTip = text;
        }

        block.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        return block;
    }

    private static TextBlock Cell(string text, string brushKey, FontWeight weight)
    {
        var block = new TextBlock
        {
            Text = text,
            FontWeight = weight,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 12, 3),
        };

        block.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        return block;
    }

    private static void AddToGrid(Grid grid, UIElement? element, int row, int column)
    {
        if (element is null)
        {
            return;
        }

        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        grid.Children.Add(element);
    }

    private static Border? CreateMarkOrNull(RowLevel level)
    {
        if (level == RowLevel.Normal)
        {
            return null;
        }

        var mark = CreateMark(level, 18);
        mark.Margin = new Thickness(0, 4, 0, 0);
        return mark;
    }

    private static Border CreateMark(RowLevel level, double size)
    {
        var good = level == RowLevel.Good;
        var mark = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        // Brushes are linked by key so the cards follow a theme change.
        mark.SetResourceReference(Border.BackgroundProperty, good ? "GoodBrush" : "WarningBrush");
        var glyph = new TextBlock
        {
            Text = good ? "✓" : "!",
            FontSize = size * 0.6,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        glyph.SetResourceReference(TextBlock.ForegroundProperty, "MarkTextBrush");

        // A screen reader would read the glyph as "check mark" or "exclamation mark": say what it means.
        AutomationProperties.SetName(glyph, Text.Get(good ? TextKeys.ReportStatusGood : TextKeys.ReportStatusWarning));
        mark.Child = glyph;
        return mark;
    }

    private static Style Res(string key) => (Style)Application.Current.FindResource(key);
}
