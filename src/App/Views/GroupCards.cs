using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Vetrino.Core.Overview;

namespace Vetrino.App.Views;

/// <summary>
/// Draws a section made of blocks, such as the network adapters: one card with a block for each, a name and
/// an address that stand out, a quiet line under the name (the model and the detail rows), the main figures
/// below in equal columns, the main block outlined, and the less important blocks (virtual adapters) folded
/// away under one heading.
/// </summary>
internal static class GroupCards
{
    // The figures sit in columns of this width or more, four to a row, and every block uses the same columns, so they line up.
    private const double ColumnWidth = 130;
    private const double ColumnGap = 12;
    private const int ColumnsPerRow = 4;

    public static UIElement Build(ViewSection section)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = section.Title,
            Style = Res("CardTitle"),
            Margin = new Thickness(0, 0, 0, 10),
        });

        for (var i = 0; i < section.Groups.Count; i++)
        {
            stack.Children.Add(BuildBlock(section.Groups[i], muted: false, top: i == 0 ? 0 : 8));
        }

        if (section.FoldedGroups.Count > 0)
        {
            stack.Children.Add(BuildFolded(section, top: section.Groups.Count == 0 ? 0 : 12));
        }

        return new Border { Style = Res("Card"), Margin = new Thickness(0, 0, 0, 12), Child = stack };
    }

    // The blocks of the less important adapters stay closed until asked for, and are only built then.
    private static UIElement BuildFolded(ViewSection section, double top)
    {
        var title = section.FoldedTitle ?? string.Empty;
        var header = new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold };
        header.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");

        var expander = new Expander { Style = Res("SectionExpander"), Header = header, Margin = new Thickness(0, top, 0, 0) };
        AutomationProperties.SetName(expander, title);
        expander.Expanded += (_, _) => expander.Content ??= BuildFoldedBlocks(section.FoldedGroups);
        return expander;
    }

    private static StackPanel BuildFoldedBlocks(IReadOnlyList<ViewGroup> groups)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        for (var i = 0; i < groups.Count; i++)
        {
            stack.Children.Add(BuildBlock(groups[i], muted: true, top: i == 0 ? 0 : 8));
        }

        return stack;
    }

    private static Border BuildBlock(ViewGroup group, bool muted, double top)
    {
        var stack = new StackPanel();
        stack.Children.Add(BuildHeader(group, muted));

        var figures = group.Rows.Where(r => !r.IsDetail).ToList();
        if (figures.Count > 0)
        {
            var line = new Border { Height = 1, Margin = new Thickness(0, 10, 0, 10) };
            line.SetResourceReference(Border.BackgroundProperty, "CardBorderBrush");
            stack.Children.Add(line);
            stack.Children.Add(BuildFields(figures));
        }

        var block = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 10, 14, 12),
            Margin = new Thickness(0, top, 0, 0),
            Child = stack,
        };

        // The main block is outlined in the accent colour; the others have the quiet border of a card.
        block.SetResourceReference(Border.BackgroundProperty, "WindowBrush");
        block.SetResourceReference(Border.BorderBrushProperty, group.Badge is null ? "CardBorderBrush" : "AccentBrush");

        var name = group.Badge is null ? $"{group.Title}, {group.Value}" : $"{group.Title}, {group.Value}, {group.Badge}";
        AutomationProperties.SetName(block, name);
        return block;
    }

    // Name and badge on the left, the address on the right, the model of the adapter in a quiet line below.
    private static Grid BuildHeader(ViewGroup group, bool muted)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel();
        var nameLine = new WrapPanel();
        var title = new TextBlock
        {
            Text = group.Title,
            FontSize = 15,
            FontWeight = muted ? FontWeights.Normal : FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        nameLine.Children.Add(title);

        if (group.Badge is not null)
        {
            nameLine.Children.Add(Badge(group.Badge));
        }

        left.Children.Add(nameLine);

        // The model of the adapter and the detail rows (the MAC address) in one quiet line.
        var quiet = new List<string>();
        if (!string.IsNullOrWhiteSpace(group.Detail))
        {
            quiet.Add(group.Detail);
        }

        quiet.AddRange(group.Rows.Where(r => r.IsDetail).Select(r => $"{r.Label} {r.Value}"));
        if (quiet.Count > 0)
        {
            var detail = new TextBlock
            {
                Text = string.Join("  ·  ", quiet),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0),
            };
            detail.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            left.Children.Add(detail);
        }

        grid.Children.Add(left);

        var value = new TextBlock
        {
            Text = group.Value,
            FontSize = 16,
            FontWeight = muted ? FontWeights.Normal : FontWeights.SemiBold,
            TextAlignment = TextAlignment.Right,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 300,
            Margin = new Thickness(16, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Top,
        };
        value.SetResourceReference(TextBlock.ForegroundProperty, muted ? "MutedTextBrush" : "TextBrush");
        Grid.SetColumn(value, 1);
        grid.Children.Add(value);
        return grid;
    }

    private static Border Badge(string text)
    {
        var label = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold };
        label.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

        var badge = new Border
        {
            Padding = new Thickness(8, 1, 8, 2),
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Child = label,
        };
        badge.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        return badge;
    }

    // Small label above, value below, in columns of the same width in every block.
    private static TilePanel BuildFields(IReadOnlyList<ViewRow> rows)
    {
        var panel = new TilePanel { MinTileWidth = ColumnWidth, Gap = ColumnGap, FullRow = ColumnsPerRow };
        foreach (var row in rows)
        {
            var label = new TextBlock { Text = row.Label, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = row.Label };
            label.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");

            var value = new TextBlock { Text = row.Value, FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            value.SetResourceReference(TextBlock.ForegroundProperty, row.Level == RowLevel.Warning ? "WarningBrush" : "TextBrush");

            var field = new StackPanel();
            field.Children.Add(label);
            field.Children.Add(value);
            panel.Children.Add(field);
        }

        return panel;
    }

    private static Style Res(string key) => (Style)Application.Current.FindResource(key);
}
