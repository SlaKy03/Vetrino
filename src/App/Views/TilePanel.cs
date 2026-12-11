using System.Windows;
using System.Windows.Controls;

namespace Vetrino.App.Views;

/// <summary>
/// Lays tiles out in rows that fill the whole width: as many columns as fit, but never more than leave a
/// ragged last row when a better split exists. Every tile in a row has the height of the tallest one.
/// </summary>
internal sealed class TilePanel : Panel
{
    public double MinTileWidth { get; init; } = 200;

    public double Gap { get; init; } = 12;

    /// <summary>
    /// How many tiles a full row holds, when it is known (0 when not). The columns are then the most that fit and
    /// divide it evenly, so a row is never left with a lone tile, and a panel with fewer tiles keeps the same
    /// columns. Used when several panels are stacked and their columns should line up.
    /// </summary>
    public int FullRow { get; init; }

    private int Columns(double width)
    {
        var count = InternalChildren.Count;
        var most = Math.Max(1, (int)((width + Gap) / (MinTileWidth + Gap)));
        if (FullRow > 0)
        {
            for (var columns = Math.Min(most, FullRow); columns > 1; columns--)
            {
                if (FullRow % columns == 0)
                {
                    return columns;
                }
            }

            return 1;
        }

        most = Math.Min(most, Math.Max(1, count));

        // Fewest empty places in the last row; on a tie, the wider split.
        var best = most;
        var bestEmpty = int.MaxValue;
        // One column only when nothing else fits: a single stack of tiles looks lost on a wide page.
        for (var columns = most; columns >= Math.Min(2, most); columns--)
        {
            var empty = (columns - (count % columns)) % columns;
            if (empty < bestEmpty)
            {
                best = columns;
                bestEmpty = empty;
            }
        }

        return best;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? (MinTileWidth * 3) + (Gap * 2) : availableSize.Width;
        var columns = Columns(width);
        var tileWidth = (width - (Gap * (columns - 1))) / columns;

        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(tileWidth, double.PositiveInfinity));
        }

        var height = 0.0;
        var rows = 0;
        for (var start = 0; start < InternalChildren.Count; start += columns)
        {
            var end = Math.Min(start + columns, InternalChildren.Count);
            var rowHeight = 0.0;
            for (var i = start; i < end; i++)
            {
                rowHeight = Math.Max(rowHeight, InternalChildren[i].DesiredSize.Height);
            }

            height += rowHeight;
            rows++;
        }

        return new Size(width, height + (Gap * Math.Max(0, rows - 1)));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = Columns(finalSize.Width);
        var tileWidth = (finalSize.Width - (Gap * (columns - 1))) / columns;

        var y = 0.0;
        for (var start = 0; start < InternalChildren.Count; start += columns)
        {
            var end = Math.Min(start + columns, InternalChildren.Count);
            var rowHeight = 0.0;
            for (var i = start; i < end; i++)
            {
                rowHeight = Math.Max(rowHeight, InternalChildren[i].DesiredSize.Height);
            }

            for (var i = start; i < end; i++)
            {
                InternalChildren[i].Arrange(new Rect((i - start) * (tileWidth + Gap), y, tileWidth, rowHeight));
            }

            y += rowHeight + Gap;
        }

        return finalSize;
    }
}
