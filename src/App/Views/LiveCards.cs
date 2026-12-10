using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Vetrino.App.Live;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;

namespace Vetrino.App.Views;

/// <summary>
/// Two charts of the last minute, processor and memory, read once a second. The history keeps filling while
/// the page is hidden, so the charts are already full when the user comes back.
/// </summary>
internal sealed class LiveCards
{
    private readonly LiveMetrics _metrics = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Sparkline _memoryChart = new();
    private readonly Sparkline _cpuChart = new();
    private readonly TextBlock _memoryValue = new();
    private readonly TextBlock _cpuValue = new();

    public LiveCards()
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var memory = Card(Text.Get(TextKeys.DashboardMemoryChart), _memoryValue, _memoryChart, new Thickness(0, 0, 6, 0));
        var cpu = Card(Text.Get(TextKeys.DashboardCpuChart), _cpuValue, _cpuChart, new Thickness(6, 0, 0, 0));
        Grid.SetColumn(cpu, 1);
        grid.Children.Add(memory);
        grid.Children.Add(cpu);
        Root = grid;

        _timer.Tick += (_, _) => Sample();
        Sample();
    }

    public UIElement Root { get; }

    public void Start() => _timer.Start();

    public void Stop() => _timer.Stop();

    /// <summary>Takes one reading and draws it. Also used by the screenshots to fill the charts.</summary>
    internal void Sample()
    {
        var sample = _metrics.Read();
        _memoryChart.Add(sample.MemoryPercent);
        _cpuChart.Add(sample.CpuPercent);

        var memoryText = Text.Format(
            TextKeys.DashboardMemoryLive,
            Math.Round(sample.MemoryPercent).ToString("0", System.Globalization.CultureInfo.CurrentCulture),
            ByteSize.Format(sample.MemoryTotalBytes - sample.MemoryAvailableBytes),
            ByteSize.Format(sample.MemoryTotalBytes));
        var cpuText = Text.Format(TextKeys.DashboardCpuLive, Math.Round(sample.CpuPercent).ToString("0", System.Globalization.CultureInfo.CurrentCulture));

        _memoryValue.Text = memoryText;
        _cpuValue.Text = cpuText;
        AutomationProperties.SetName(_memoryChart, Text.Format(TextKeys.DashboardChartName, Text.Get(TextKeys.DashboardMemoryChart), memoryText));
        AutomationProperties.SetName(_cpuChart, Text.Format(TextKeys.DashboardChartName, Text.Get(TextKeys.DashboardCpuChart), cpuText));
    }

    private static Border Card(string title, TextBlock value, Sparkline chart, Thickness margin)
    {
        var heading = new TextBlock { Text = title, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
        heading.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");

        value.FontSize = 15;
        value.FontWeight = FontWeights.SemiBold;
        value.Margin = new Thickness(0, 2, 0, 0);
        value.TextTrimming = TextTrimming.CharacterEllipsis;
        value.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

        chart.Height = 64;
        chart.Margin = new Thickness(0, 10, 0, 0);

        var stack = new StackPanel();
        stack.Children.Add(heading);
        stack.Children.Add(value);
        stack.Children.Add(chart);

        return new Border
        {
            Style = (Style)Application.Current.FindResource("Card"),
            Padding = new Thickness(16, 12, 16, 12),
            Margin = margin,
            Child = stack,
        };
    }
}
