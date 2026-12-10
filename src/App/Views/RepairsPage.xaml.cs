using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Safety;

namespace Vetrino.App.Views;

/// <summary>
/// Repairs page: one card per repair, each with Simulate and Run. Runs happen on a worker thread, the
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

    public RepairsPage()
    {
        InitializeComponent();
        BuildCards();
        AdminBanner.Visibility = RepairEnvironment.FromSystem().IsAdministrator ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void Attach(SessionState session) => _session = session;

    // The repairs as tiles, two or three to a row: icon and title on top, what it does, then the two buttons
    // at the bottom, so the whole list fits on one screen and every button sits in the same place.
    private void BuildCards()
    {
        var tiles = new TilePanel { MinTileWidth = 300, Gap = 12 };
        foreach (var info in RepairCatalog.All)
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            DockPanel.SetDock(buttons, Dock.Bottom);
            buttons.Children.Add(MakeButton(info, ExecutionMode.Simulate, TextKeys.RepairsSimulate, "SecondaryButton"));
            buttons.Children.Add(MakeButton(info, ExecutionMode.Apply, TextKeys.RepairsRun, "PrimaryButton"));

            var icon = new TextBlock
            {
                Text = RepairIcons.Glyph(info.Id),
                FontFamily = new System.Windows.Media.FontFamily(RepairIcons.FontFamily),
                FontSize = 20,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
            };
            icon.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

            var title = new DockPanel();
            title.Children.Add(icon);
            title.Children.Add(new TextBlock { Text = info.Title, Style = Res("CardTitle"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });

            var text = new StackPanel();
            text.Children.Add(title);
            text.Children.Add(Muted(info.Description, new Thickness(0, 8, 0, 0)));

            if (info.Warning is { } warning)
            {
                var block = Muted("! " + warning, new Thickness(0, 6, 0, 0));
                block.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
                text.Children.Add(block);
            }

            if (info.IsSlow)
            {
                text.Children.Add(Muted(Text.Get(TextKeys.RepairSlow), new Thickness(0, 6, 0, 0)));
            }

            var dock = new DockPanel { LastChildFill = true };
            dock.Children.Add(buttons);
            dock.Children.Add(text);

            tiles.Children.Add(new Border
            {
                Style = Res("Card"),
                Padding = new Thickness(18, 14, 18, 14),
                Child = dock,
            });
        }

        CardsPanel.Children.Add(tiles);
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
    internal async Task StartAsync(RepairInfo info, ExecutionMode mode)
    {
        if (_busy || RunningChange.IsActive)
        {
            // A quick action or a button pressed while another change runs: say so instead of doing nothing.
            StatusText.Text = Text.Get(TextKeys.RepairsBusyWait);
            return;
        }

        // The title bar switch wins over the button: with it on, even Run only simulates.
        if (_session.Simulation)
        {
            mode = ExecutionMode.Simulate;
        }

        var owner = Window.GetWindow(this);
        using var running = RunningChange.Begin();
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
                var plan = RepairPlanner.CreateDefault(safety).Plan(info.Id, AppendOutput);
                return safety.CreateRunner(new WindowConfirmationPrompt(owner)).Run(plan, mode);
            });

            if (!report.WasCancelled)
            {
                _session.Runs.Add(report);
                SectionCards.Fill(ResultPanel, new RepairsViewBuilder().Build([report]));
            }

            StatusText.Text = Summary(info, report);
            ScrollToProgress();
        }
        catch (Exception ex)
        {
            StatusText.Text = Text.Format(TextKeys.RepairsFailed, info.Title, ex.Message);
        }
        finally
        {
            SetBusy(false);

            // Lines still queued from the worker thread run first: this callback has a lower priority.
            await Dispatcher.InvokeAsync(ShowFinishedOutput, DispatcherPriority.Background);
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
