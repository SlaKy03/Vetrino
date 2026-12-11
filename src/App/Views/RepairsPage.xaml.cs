using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Vetrino.Core;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Safety;

namespace Vetrino.App.Views;

/// <summary>
/// Repairs page: one row per repair, each with Simulate and Run. Runs happen on a worker thread, the
/// confirmation is a dialog, and the output of the commands is shown while they work.
/// </summary>
public partial class RepairsPage : UserControl
{
    private const int MaxOutputLines = 500;
    private const int LiveLines = 5;

    private readonly List<string> _outputLines = [];
    private readonly List<Button> _repairButtons = [];
    private SessionState _session = new();
    private bool _busy;
    private CancellationTokenSource? _stop;
    private string _runningTitle = string.Empty;

    public RepairsPage()
    {
        InitializeComponent();
        BuildCards();
        AdminBanner.Visibility = RepairEnvironment.FromSystem().IsAdministrator ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void Attach(SessionState session) => _session = session;

    // The repairs as one list, a row each: icon, title and what it does, then Simulate and Run on the right. Every
    // repair fits on one screen, the buttons sit in the same column, and the result appears right below.
    private void BuildCards()
    {
        var list = new StackPanel();
        var first = true;
        // Temporary files have their own page, Cleanup, which measures them first; the console keeps `repair temp`.
        foreach (var info in RepairCatalog.All.Where(r => r.Id != RepairId.TempFiles))
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 0, 0) };
            buttons.Children.Add(MakeButton(info, ExecutionMode.Simulate, TextKeys.RepairsSimulate, "SecondaryButton"));
            buttons.Children.Add(MakeButton(info, ExecutionMode.Apply, TextKeys.RepairsRun, "PrimaryButton"));
            Grid.SetColumn(buttons, 2);

            var icon = new TextBlock
            {
                Text = RepairIcons.Glyph(info.Id),
                FontFamily = new System.Windows.Media.FontFamily(RepairIcons.FontFamily),
                FontSize = 20,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 2, 14, 0),
            };
            icon.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(text, 1);
            text.Children.Add(new TextBlock { Text = info.Title, Style = Res("CardTitle"), TextWrapping = TextWrapping.Wrap });
            var description = info.IsSlow ? $"{info.Description} {Text.Get(TextKeys.RepairSlow)}" : info.Description;

            // Two lines at most, so every repair fits on one screen; the whole text is in the tooltip and is read
            // by screen readers.
            var summary = Muted(description, new Thickness(0, 4, 0, 0));
            summary.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            summary.LineHeight = 18;
            summary.MaxHeight = 36;
            summary.TextTrimming = TextTrimming.WordEllipsis;
            summary.ToolTip = new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap, MaxWidth = 480 };
            AutomationProperties.SetName(summary, description);
            text.Children.Add(summary);

            if (info.Warning is { } warning)
            {
                var block = Muted("! " + warning, new Thickness(0, 4, 0, 0));
                block.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
                text.Children.Add(block);
            }

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(icon);
            row.Children.Add(text);
            row.Children.Add(buttons);

            // A thin line between rows; none above the first.
            var cell = new Border
            {
                Padding = new Thickness(0, 14, 0, 14),
                BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0),
                Child = row,
            };
            cell.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
            list.Children.Add(cell);
            first = false;
        }

        CardsPanel.Children.Add(new Border
        {
            Style = Res("Card"),
            Padding = new Thickness(20, 2, 20, 2),
            Child = list,
        });
    }

    private Button MakeButton(RepairInfo info, ExecutionMode mode, string textKey, string styleKey)
    {
        var label = Text.Get(textKey);
        var button = new Button
        {
            Content = label,
            Style = Res(styleKey),
            Tag = new RepairAction(info, mode),
            Margin = new Thickness(mode == ExecutionMode.Simulate ? 0 : 10, 0, 0, 0),
        };

        // Every card has the same two labels, so a screen reader needs the name of the repair too.
        AutomationProperties.SetName(button, $"{label}: {info.Title}");
        button.Click += OnRepairClick;
        _repairButtons.Add(button);
        return button;
    }

    private async void OnRepairClick(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).Tag is RepairAction(var info, var mode))
        {
            await StartAsync(info, mode);
        }
    }

    /// <summary>Runs a repair as if its button had been pressed. Ignored while another repair is running.</summary>
    /// <returns>True when the repair ran to the end without being cancelled and without failures.</returns>
    internal async Task<bool> StartAsync(RepairInfo info, ExecutionMode mode)
    {
        if (_busy || RunningChange.IsActive)
        {
            // A quick action or a button pressed while another change runs: say so instead of doing nothing.
            StatusText.Text = Text.Get(TextKeys.RepairsBusyWait);
            return false;
        }

        // The title bar switch wins over the button: with it on, even Run only simulates.
        if (_session.Simulation)
        {
            mode = ExecutionMode.Simulate;
        }

        var owner = Window.GetWindow(this);
        var succeeded = false;
        using var stop = new CancellationTokenSource();
        using var running = RunningChange.Begin(stop.Cancel);
        var token = stop.Token;
        _stop = stop;
        _runningTitle = info.Title;
        StopButton.IsEnabled = true;
        StopButton.Visibility = Visibility.Collapsed;
        SetBusy(true);
        _outputLines.Clear();
        OutputBox.Clear();
        LiveOutput.Text = string.Empty;
        OutputCard.Visibility = Visibility.Collapsed;
        RunningCard.Visibility = Visibility.Visible;
        ResultPanel.Children.Clear();
        StatusText.Text = Text.Format(mode == ExecutionMode.Simulate ? TextKeys.RepairsSimulating : TextKeys.RepairsRunning, info.Title);
        ScrollToProgress();

        try
        {
            // Planning, confirmation and the commands run on a worker thread, so the window never freezes.
            var report = await Task.Run(() =>
            {
                var safety = SafetyServices.CreateDefault();
                var plan = RepairPlanner.CreateDefault(safety).Plan(info.Id, new RepairRun(AppendOutput, token));

                // Only a Windows tool can be ended halfway; stopping a service or renaming a folder takes a moment.
                if (mode == ExecutionMode.Apply && plan.Changes.Any(c => c.Kind == ChangeKind.RunCommand))
                {
                    Dispatcher.InvokeAsync(() => StopButton.Visibility = Visibility.Visible);
                }

                return safety.CreateRunner(new WindowConfirmationPrompt(owner)).Run(plan, mode);
            });

            if (!report.WasCancelled)
            {
                _session.Runs.Add(report);
                SectionCards.Fill(ResultPanel, new RepairsViewBuilder().Build([report]));
            }

            succeeded = !report.WasCancelled && !report.HasFailures;
            StatusText.Text = Summary(info, report);
            ScrollToProgress();
        }
        catch (Exception ex)
        {
            StatusText.Text = Text.Format(TextKeys.RepairsFailed, info.Title, ex.Message);
        }
        finally
        {
            _stop = null;
            SetBusy(false);

            // Lines still queued from the worker thread run first: this callback has a lower priority.
            await Dispatcher.InvokeAsync(ShowFinishedOutput, DispatcherPriority.Background);
        }

        return succeeded;
    }

    /// <summary>
    /// Runs several repairs one after the other, each with its own confirmation. It stops at the first one that is
    /// declined, blocked or fails, so a later step never runs on top of a broken earlier one.
    /// </summary>
    internal async Task StartSequenceAsync(IReadOnlyList<RepairId> ids, ExecutionMode mode)
    {
        foreach (var id in ids)
        {
            if (!await StartAsync(RepairCatalog.Get(id), mode))
            {
                return;
            }
        }
    }

    // The repairs sit above the progress and the result: once a repair starts or ends, the page scrolls so the
    // status line is at the top and what happens can be seen without looking for it.
    private void ScrollToProgress() =>
        Dispatcher.InvokeAsync(
            () =>
            {
                if (PageScroll.Content is UIElement content && StatusText.IsVisible)
                {
                    var y = StatusText.TranslatePoint(new Point(0, 0), content).Y;
                    PageScroll.ScrollToVerticalOffset(Math.Max(0, y - 8));
                }
            },
            DispatcherPriority.Loaded);

    private void ShowFinishedOutput()
    {
        RunningCard.Visibility = Visibility.Collapsed;
        if (_outputLines.Count == 0)
        {
            OutputCard.Visibility = Visibility.Collapsed;
            return;
        }

        ShowOutput(_outputLines);
    }

    /// <summary>Shows the full output in the folded card. Also used by the screenshots.</summary>
    internal void ShowOutput(IReadOnlyList<string> lines)
    {
        OutputBox.Text = string.Join(Environment.NewLine, lines);
        var header = Text.Format(TextKeys.RepairsOutputFull, lines.Count);
        var title = new TextBlock { Text = header, FontWeight = FontWeights.SemiBold };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        OutputExpander.Header = title;
        AutomationProperties.SetName(OutputExpander, header);
        OutputExpander.IsExpanded = false;
        OutputCard.Visibility = Visibility.Visible;
    }

    private static string Summary(RepairInfo info, RunReport report)
    {
        if (report.WasCancelled)
        {
            return Text.Format(TextKeys.RepairsCancelled, info.Title);
        }

        if (report.Results.Count == 0)
        {
            return $"{info.Title}: {Text.Get(TextKeys.RepairNothingToDo)}";
        }

        if (report.Mode == ExecutionMode.Simulate)
        {
            return Text.Format(TextKeys.RepairsSimulationDone, info.Title);
        }

        var applied = report.Count(ChangeOutcome.Applied);
        var summary = Text.Format(
            TextKeys.RepairsDone,
            info.Title,
            applied,
            report.Count(ChangeOutcome.Blocked) + report.Count(ChangeOutcome.NotFound),
            report.Count(ChangeOutcome.Failed));
        return info.NeedsRestart && applied > 0 ? $"{summary} {Text.Get(TextKeys.RepairRestartNeeded)}" : summary;
    }

    // Called from the worker thread for every line the commands write.
    private void AppendOutput(string line) =>
        Dispatcher.InvokeAsync(() =>
        {
            OutputText.Add(_outputLines, line);
            if (_outputLines.Count > MaxOutputLines)
            {
                _outputLines.RemoveAt(0);
            }

            LiveOutput.Text = string.Join(Environment.NewLine, _outputLines.Skip(Math.Max(0, _outputLines.Count - LiveLines)));
        });

    // Asked once more before a tool is ended: a repair stopped halfway has to be run again from the start.
    private void OnStopClick(object sender, RoutedEventArgs e)
    {
        if (_stop is not { IsCancellationRequested: false } stop)
        {
            return;
        }

        var answer = MessageBox.Show(
            Window.GetWindow(this)!,
            Text.Format(TextKeys.RepairsStopConfirm, _runningTitle),
            AppInfo.Name,
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);

        // The repair may have ended while the question was open.
        if (answer == MessageBoxResult.Yes && ReferenceEquals(_stop, stop))
        {
            stop.Cancel();
            StopButton.IsEnabled = false;
            StatusText.Text = Text.Format(TextKeys.RepairsStopping, _runningTitle);
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        foreach (var button in _repairButtons)
        {
            button.IsEnabled = !busy;
        }

        RestartButton.IsEnabled = !busy;
    }

    private void OnRestartClick(object sender, RoutedEventArgs e)
    {
        if (Elevation.RestartAsAdministrator() is { } problem)
        {
            StatusText.Text = Text.Format(TextKeys.RepairsRestartFailed, problem);
        }
    }

    private sealed record RepairAction(RepairInfo Info, ExecutionMode Mode);

    private static Style Res(string key) => (Style)Application.Current.FindResource(key);

    private static TextBlock Muted(string text, Thickness margin) =>
        new() { Text = text, Style = Res("MutedText"), Margin = margin };
}
