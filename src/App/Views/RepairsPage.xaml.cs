using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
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

    private void BuildCards()
    {
        foreach (var info in RepairCatalog.All)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = info.Title, Style = Res("CardTitle") });
            stack.Children.Add(Muted(info.Description, new Thickness(0, 6, 0, 0)));

            if (info.Warning is { } warning)
            {
                var block = Muted("! " + warning, new Thickness(0, 6, 0, 0));
                block.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
                stack.Children.Add(block);
            }

            if (info.IsSlow)
            {
                stack.Children.Add(Muted(Text.Get(TextKeys.RepairSlow), new Thickness(0, 6, 0, 0)));
            }

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            buttons.Children.Add(MakeButton(info, ExecutionMode.Simulate, TextKeys.RepairsSimulate, "SecondaryButton"));
            buttons.Children.Add(MakeButton(info, ExecutionMode.Apply, TextKeys.RepairsRun, "PrimaryButton"));
            stack.Children.Add(buttons);

            CardsPanel.Children.Add(new Border
            {
                Style = Res("Card"),
                Margin = new Thickness(0, 0, 0, 12),
                Child = stack,
            });
        }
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
        if (_busy)
        {
            return;
        }

        var owner = Window.GetWindow(this);
        SetBusy(true);
        _outputLines.Clear();
        OutputBox.Clear();
        OutputCard.Visibility = Visibility.Visible;
        ResultPanel.Children.Clear();
        StatusText.Text = Text.Format(mode == ExecutionMode.Simulate ? TextKeys.RepairsSimulating : TextKeys.RepairsRunning, info.Title);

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
        }
        catch (Exception ex)
        {
            StatusText.Text = Text.Format(TextKeys.RepairsFailed, info.Title, ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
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

            OutputBox.Text = string.Join(Environment.NewLine, _outputLines);
            OutputBox.ScrollToEnd();
        });

    private void SetBusy(bool busy)
    {
        _busy = busy;
        foreach (var button in _repairButtons)
        {
            button.IsEnabled = !busy;
        }

        RestartButton.IsEnabled = !busy;
        Progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnRestartClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var exe = Environment.ProcessPath ?? throw new InvalidOperationException();
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" });
            Application.Current.Shutdown();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // The user may have declined the Windows prompt.
            StatusText.Text = Text.Format(TextKeys.RepairsRestartFailed, ex.Message);
        }
    }

    private sealed record RepairAction(RepairInfo Info, ExecutionMode Mode);

    private static Style Res(string key) => (Style)Application.Current.FindResource(key);

    private static TextBlock Muted(string text, Thickness margin) =>
        new() { Text = text, Style = Res("MutedText"), Margin = margin };
}
