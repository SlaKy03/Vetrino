using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;

namespace Vetrino.App.Views;

/// <summary>Draws result sections as cards with a title and rows of mark, label and value.</summary>
internal static class SectionCards
{
    public static void Fill(Panel panel, IReadOnlyList<ViewSection> sections)
    {
        panel.Children.Clear();
        foreach (var section in sections)
        {
            panel.Children.Add(BuildCard(section));
        }
    }

    private static Border BuildCard(ViewSection section)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = section.Title,
            Style = (Style)Application.Current.FindResource("CardTitle"),
            Margin = new Thickness(0, 0, 0, 10),
        });

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (var i = 0; i < section.Rows.Count; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var row = section.Rows[i];
            AddMark(grid, i, row.Level);
            AddCell(grid, i, 1, row.Label, "MutedTextBrush", FontWeights.SemiBold);
            AddCell(grid, i, 2, row.Value, row.Level == RowLevel.Warning ? "WarningBrush" : "TextBrush", FontWeights.Normal);
        }

        stack.Children.Add(grid);
        return new Border
        {
            Style = (Style)Application.Current.FindResource("Card"),
            Margin = new Thickness(0, 0, 0, 12),
            Child = stack,
        };
    }

    private static void AddMark(Grid grid, int row, RowLevel level)
    {
        if (level == RowLevel.Normal)
        {
            return;
        }

        var good = level == RowLevel.Good;
        var mark = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(9),
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 4, 0, 0),
        };

        // Brushes are linked by key so the cards follow a theme change.
        mark.SetResourceReference(Border.BackgroundProperty, good ? "GoodBrush" : "WarningBrush");
        var glyph = new TextBlock
        {
            Text = good ? "✓" : "!",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        glyph.SetResourceReference(TextBlock.ForegroundProperty, "MarkTextBrush");

        // A screen reader would read the glyph as "check mark" or "exclamation mark": say what it means.
        AutomationProperties.SetName(glyph, Text.Get(good ? TextKeys.ReportStatusGood : TextKeys.ReportStatusWarning));
        mark.Child = glyph;

        Grid.SetRow(mark, row);
        Grid.SetColumn(mark, 0);
        grid.Children.Add(mark);
    }

    private static void AddCell(Grid grid, int row, int column, string text, string brushKey, FontWeight weight)
    {
        var block = new TextBlock
        {
            Text = text,
            FontWeight = weight,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 12, 3),
        };

        block.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        Grid.SetRow(block, row);
        Grid.SetColumn(block, column);
        grid.Children.Add(block);
    }
}
