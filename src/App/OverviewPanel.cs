using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Vetrino.Core.Overview;

namespace Vetrino.App;

/// <summary>Draws the overview sections as titled blocks of label and value rows.</summary>
internal static class OverviewPanel
{
    private static readonly Brush GoodBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x17, 0x6B, 0x2C)));
    private static readonly Brush WarningBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xB3, 0x6B, 0x00)));

    public static void Fill(Panel panel, IReadOnlyList<ViewSection> sections)
    {
        panel.Children.Clear();
        foreach (var section in sections)
        {
            panel.Children.Add(new TextBlock
            {
                Text = section.Title,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 16, 0, 6),
            });

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            for (var i = 0; i < section.Rows.Count; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var row = section.Rows[i];
                var brush = row.Level switch
                {
                    RowLevel.Good => GoodBrush,
                    RowLevel.Warning => WarningBrush,
                    _ => null,
                };

                var mark = row.Level switch
                {
                    RowLevel.Good => "✓",
                    RowLevel.Warning => "!",
                    _ => string.Empty,
                };

                AddCell(grid, i, 0, mark, brush, FontWeights.Bold);
                AddCell(grid, i, 1, row.Label, null, FontWeights.SemiBold);
                AddCell(grid, i, 2, row.Value, brush, FontWeights.Normal);
            }

            panel.Children.Add(grid);
        }
    }

    private static void AddCell(Grid grid, int row, int column, string text, Brush? brush, FontWeight weight)
    {
        var block = new TextBlock
        {
            Text = text,
            FontWeight = weight,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 8, 2),
            IsHitTestVisible = true,
        };
        if (brush is not null)
        {
            block.Foreground = brush;
        }

        Grid.SetRow(block, row);
        Grid.SetColumn(block, column);
        grid.Children.Add(block);
    }

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
