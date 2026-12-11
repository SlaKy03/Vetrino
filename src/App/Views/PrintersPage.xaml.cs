using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Vetrino.Core.Localization;
using Vetrino.Core.Printers;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.App.Views;

/// <summary>
/// Printers page: the printers with the documents waiting for each, a button to clear one queue (or all of them)
/// and one to restart the print spooler. Every action goes through simulation, confirmation and the activity log.
/// </summary>
public partial class PrintersPage : UserControl
{
    private const int JobsShown = 5;

    private SessionState _session = new();
    private PrintersScan? _scan;
    private bool _busy;

    public PrintersPage()
    {
        InitializeComponent();
        AdminBanner.Visibility = RepairEnvironment.FromSystem().IsAdministrator ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void Attach(SessionState session) => _session = session;

    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await ReadAsync();

    /// <summary>Reads the printers and the spooler again. Reads only.</summary>
    internal async Task ReadAsync()
    {
        if (_busy)
        {
            return;
        }

        SetBusy(true);
        StatusText.Text = Text.Get(TextKeys.PrintersReading);
        try
        {
            var scan = await Task.Run(() => PrinterPlanner.CreateDefault().Scan());
            ShowScan(scan);
            StatusText.Text = string.Empty;
        }
        catch (Exception ex)
        {
            StatusText.Text = Text.Format(TextKeys.PrintersReadFailed, ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>Draws a reading. Also used by the screenshots, with one made up for them.</summary>
    internal void ShowScan(PrintersScan scan)
    {
        _scan = scan;
        SpoolerStateText.Text = PrinterText.Spooler(scan.Spooler);
        PrintersPanel.Children.Clear();

        if (scan.Printers is null)
        {
            SummaryText.Text = Text.Get(TextKeys.PrintersUnreadable);
        }
        else if (scan.Printers.Count == 0)
        {
            SummaryText.Text = Text.Get(TextKeys.PrintersEmpty);
        }
        else
        {
            SummaryText.Text = Text.Format(TextKeys.PrintersSummary, scan.Printers.Count, scan.TotalJobs);
            var list = new StackPanel();
            foreach (var printer in scan.Printers)
            {
                list.Children.Add(Row(printer, list.Children.Count == 0));
            }

            PrintersPanel.Children.Add(new Border { Style = Res("Card"), Padding = new Thickness(20, 2, 20, 2), Child = list });
        }

        UpdateButtons();
    }

    private FrameworkElement Row(PrinterInfo printer, bool isFirst)
    {
        var icon = new TextBlock
        {
            Text = "",
            FontFamily = new FontFamily(RepairIcons.FontFamily),
            FontSize = 20,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 14, 0),
        };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

        var text = new StackPanel();
        Grid.SetColumn(text, 1);
        var name = printer.IsDefault ? $"{printer.Name} · {Text.Get(TextKeys.PrintersDefault)}" : printer.Name;
        text.Children.Add(new TextBlock { Text = name, Style = Res("CardTitle"), TextWrapping = TextWrapping.Wrap });
        text.Children.Add(Muted(Text.Format(TextKeys.PrintersPorts, printer.Driver, printer.Port), new Thickness(0, 4, 0, 0)));

        var state = Muted(PrinterText.State(printer.State) + " · " + PrinterText.Jobs(printer), new Thickness(0, 4, 0, 0));
        state.FontWeight = FontWeights.SemiBold;
        state.SetResourceReference(
            TextBlock.ForegroundProperty,
            printer.State is PrinterState.Offline or PrinterState.NeedsAttention or PrinterState.NotResponding ? "WarningBrush" : "GoodBrush");
        text.Children.Add(state);

        foreach (var job in printer.Jobs.Take(JobsShown))
        {
            text.Children.Add(Muted("• " + Text.Format(TextKeys.PrintersJobLine, job.Document, job.Owner), new Thickness(0, 2, 0, 0)));
        }

        if (printer.Jobs.Count > JobsShown)
        {
            text.Children.Add(Muted(Text.Format(TextKeys.PrintersMoreJobs, printer.Jobs.Count - JobsShown), new Thickness(0, 2, 0, 0)));
        }

        var clear = new Button
        {
            Content = Text.Get(TextKeys.PrintersClearQueue),
            Style = Res("SecondaryButton"),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(16, 0, 0, 0),
            IsEnabled = printer.Jobs.Count > 0 && !_busy,
            Tag = printer.Name,
        };
        AutomationProperties.SetName(clear, Text.Format(TextKeys.PrintersClearName, printer.Name));
        clear.Click += OnClearOneClick;
        Grid.SetColumn(clear, 2);

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(icon);
        row.Children.Add(text);
        row.Children.Add(clear);

        var cell = new Border
        {
            Padding = new Thickness(0, 14, 0, 14),
            BorderThickness = new Thickness(0, isFirst ? 0 : 1, 0, 0),
            Child = row,
        };
        cell.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
        return cell;
    }

    private async void OnClearOneClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name })
        {
            await RunAsync(planner => planner.ClearQueues([name]), TextKeys.PrintersClearing);
        }
    }

    private async void OnClearAllClick(object sender, RoutedEventArgs e)
    {
        var names = (_scan?.Printers ?? []).Where(p => p.Jobs.Count > 0).Select(p => p.Name).ToList();
        await RunAsync(planner => planner.ClearQueues(names), TextKeys.PrintersClearing);
    }

    private async void OnRestartSpoolerClick(object sender, RoutedEventArgs e) =>
        await RunAsync(planner => planner.RestartSpooler(), TextKeys.PrintersRestarting);

    private async Task RunAsync(Func<PrinterPlanner, ActionPlan> plan, string workingKey)
    {
        if (_busy)
        {
            return;
        }

        if (RunningChange.IsActive)
        {
            StatusText.Text = Text.Get(TextKeys.RepairsBusyWait);
            return;
        }

        // The title bar switch wins over the buttons: with it on, everything is only simulated.
        var mode = _session.Simulation ? ExecutionMode.Simulate : ExecutionMode.Apply;
        var owner = Window.GetWindow(this);
        using var running = RunningChange.Begin();
        SetBusy(true);
        StatusText.Text = Text.Get(mode == ExecutionMode.Simulate ? TextKeys.PrintersSimulating : workingKey);

        try
        {
            // Planning, confirmation and the changes run on a worker thread; the printers are then read again.
            var (report, scan) = await Task.Run(() =>
            {
                var safety = SafetyServices.CreateDefault();
                var planner = PrinterPlanner.CreateDefault();
                var run = safety.CreateRunner(new WindowConfirmationPrompt(owner)).Run(plan(planner), mode);
                return (run, planner.Scan());
            });

            ShowScan(scan);
            if (!report.WasCancelled)
            {
                _session.Runs.Add(report);
            }

            StatusText.Text = Summary(report);
        }
        catch (Exception ex)
        {
            StatusText.Text = Text.Format(TextKeys.PrintersFailed, ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    internal static string Summary(RunReport report)
    {
        if (report.WasCancelled)
        {
            return Text.Get(TextKeys.PrintersCancelled);
        }

        var skipped = Number(report.Count(ChangeOutcome.Blocked) + report.Count(ChangeOutcome.NotFound));
        if (report.Mode == ExecutionMode.Simulate)
        {
            return Text.Format(TextKeys.PrintersSimulationDone, report.Title, Number(report.Count(ChangeOutcome.Simulated)), skipped);
        }

        return Text.Format(TextKeys.PrintersDone, report.Title, Number(report.Count(ChangeOutcome.Applied)), skipped, Number(report.Count(ChangeOutcome.Failed)));
    }

    private static string Number(int value) => value.ToString("N0", CultureInfo.CurrentCulture);

    private void SetBusy(bool busy)
    {
        _busy = busy;
        RefreshButton.IsEnabled = !busy;
        RestartAdminButton.IsEnabled = !busy;
        RunningCard.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var spooler = _scan?.Spooler;
        RestartSpoolerButton.IsEnabled = !_busy && spooler is not null;
        ClearAllButton.IsEnabled = !_busy && _scan?.TotalJobs > 0;
        foreach (var button in PrintersPanel.Children.OfType<Border>().SelectMany(b => FindButtons(b)))
        {
            button.IsEnabled = !_busy && button.Tag is string name && HasJobs(name);
        }
    }

    private bool HasJobs(string printerName) =>
        _scan?.Printers?.Any(p => p.Name == printerName && p.Jobs.Count > 0) == true;

    private static IEnumerable<Button> FindButtons(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is Button button)
            {
                yield return button;
            }

            foreach (var inner in FindButtons(child))
            {
                yield return inner;
            }
        }
    }

    private void OnRestartAdminClick(object sender, RoutedEventArgs e)
    {
        if (Elevation.RestartAsAdministrator() is { } problem)
        {
            StatusText.Text = Text.Format(TextKeys.RepairsRestartFailed, problem);
        }
    }

    private static Style Res(string key) => (Style)Application.Current.FindResource(key);

    private static TextBlock Muted(string text, Thickness margin) =>
        new() { Text = text, Style = Res("MutedText"), Margin = margin, TextWrapping = TextWrapping.Wrap };
}
