using System.Windows;
using System.Windows.Media;

namespace Vetrino.App.Views;

/// <summary>
/// A small line chart of the last readings, from 0 to 100 percent, newest on the right. Drawn in the accent
/// colour of the current theme; the page that owns it names it for screen readers and writes the value next to it.
/// </summary>
internal sealed class Sparkline : FrameworkElement
{
    private readonly List<double> _values = [];

    public int Capacity { get; init; } = 60;

    public void Add(double percent)
    {
        _values.Add(Math.Clamp(percent, 0, 100));
        if (_values.Count > Capacity)
        {
            _values.RemoveAt(0);
        }

        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width < 2 || height < 2)
        {
            return;
        }

        var accent = TryFindResource("AccentBrush") as Brush ?? Brushes.Gray;

        // A faint baseline at half height helps to read the scale.
        var grid = TryFindResource("CardBorderBrush") as Brush ?? Brushes.Gray;
        drawingContext.DrawLine(new Pen(grid, 1), new Point(0, height / 2), new Point(width, height / 2));

        if (_values.Count < 2)
        {
            return;
        }

        var step = width / (Capacity - 1);
        var left = width - (_values.Count - 1) * step;
        var points = _values.Select((v, i) => new Point(left + i * step, height - 2 - v / 100 * (height - 4))).ToList();

        var area = new StreamGeometry();
        using (var context = area.Open())
        {
            context.BeginFigure(new Point(points[0].X, height), isFilled: true, isClosed: true);
            context.PolyLineTo(points, isStroked: false, isSmoothJoin: false);
            context.LineTo(new Point(points[^1].X, height), isStroked: false, isSmoothJoin: false);
        }

        area.Freeze();
        drawingContext.PushOpacity(0.2);
        drawingContext.DrawGeometry(accent, null, area);
        drawingContext.Pop();

        var line = new StreamGeometry();
        using (var context = line.Open())
        {
            context.BeginFigure(points[0], isFilled: false, isClosed: false);
            context.PolyLineTo(points.Skip(1).ToList(), isStroked: true, isSmoothJoin: true);
        }

        line.Freeze();
        drawingContext.DrawGeometry(null, new Pen(accent, 1.6) { LineJoin = PenLineJoin.Round }, line);
    }
}
