using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Vetrino.Core.Overview;

namespace Vetrino.App.Views;

/// <summary>Draws the dashboard tiles: a small title, one big value, a line of detail and sometimes a bar.</summary>
internal static class DashboardCards
{
    private const double TileWidth = 228;

    public static UIElement BuildTiles(IReadOnlyList<DashboardTile> tiles)
    {
        var panel = new WrapPanel();
        foreach (var tile in tiles)
        {
            panel.Children.Add(BuildTile(tile));
        }

        return panel;
    }

    private static Border BuildTile(DashboardTile tile)
    {
        var stack = new StackPanel();

        var title = new TextBlock { Text = tile.Title, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
        title.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
        stack.Children.Add(title);

        var value = new TextBlock
        {
            Text = tile.Value,
            FontSize = 19,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 4, 0, 0),
            ToolTip = tile.Value,
        };
        value.SetResourceReference(
            TextBlock.ForegroundProperty,
            tile.Level switch { RowLevel.Warning => "WarningBrush", RowLevel.Good => "GoodBrush", _ => "TextBrush" });
        stack.Children.Add(value);

        if (!string.IsNullOrWhiteSpace(tile.Detail))
        {
            var detail = new TextBlock
            {
                Text = tile.Detail,
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 0),
                ToolTip = tile.Detail,
            };
            detail.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            stack.Children.Add(detail);
        }

        if (tile.Fraction is { } fraction)
        {
            var bar = new ProgressBar { Minimum = 0, Maximum = 100, Value = fraction * 100, Height = 5, Margin = new Thickness(0, 10, 0, 0) };
            if (tile.Level == RowLevel.Warning)
            {
                bar.SetResourceReference(Control.ForegroundProperty, "WarningBrush");
            }

            AutomationProperties.SetName(bar, tile.Title);
            stack.Children.Add(bar);
        }

        var border = new Border
        {
            Style = (Style)Application.Current.FindResource("Card"),
            Padding = new Thickness(16, 12, 16, 12),
            Width = TileWidth,
            Margin = new Thickness(0, 0, 12, 12),
            Child = stack,
        };
        AutomationProperties.SetName(border, $"{tile.Title}: {tile.Value}. {tile.Detail}");
        return border;
    }
}
