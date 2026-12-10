using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Startup;

namespace Vetrino.App.Views;

/// <summary>
/// Startup page: programs that start with Windows and scheduled tasks that are not part of Windows, each
/// with a button that turns it off or back on. Reading and changes run on a worker thread; a real change
/// asks for confirmation first, and the list is read again afterwards so it always shows the PC as it is.
/// </summary>
public partial class StartupPage : UserControl
{
    private readonly bool _administrator = RepairEnvironment.FromSystem().IsAdministrator;
    private readonly List<Button> _itemButtons = [];
    private SessionState _session = new();
    private RunReport? _lastRun;
    private bool _busy;

    public StartupPage()
    {
        InitializeComponent();
        AdminBanner.Visibility = _administrator ? Visibility.Collapsed : Visibility.Visible;
        Result.ShowEmpty(Text.Get(TextKeys.StartupEmpty));
    }

    internal void Attach(SessionState session) => _session = session;

    private async void OnReadClick(object? sender, EventArgs e) => await ReadAsync();

    /// <summary>Reads the startup list in the background. Also used when the window opens.</summary>
    internal async Task ReadAsync()
    {
        if (_busy)
        {
            return;
        }

        SetBusy(true);
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Get(TextKeys.StartupLoading));

        try
        {
            var list = await Task.Run(() => StartupPlanner.CreateDefault().Read());
            _lastRun = null;
            ShowList(list);
        }
        catch (Exception ex)
        {
            Result.ShowError(Text.Format(TextKeys.StartupFailed, ex.Message));
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnItemClick(object sender, RoutedEventArgs e)
    {
        if (_busy || ((Button)sender).Tag is not StartupEntry entry)
        {
            return;
        }

        if (RunningChange.IsActive)
        {
            StatusText.Text = Text.Get(TextKeys.RepairsBusyWait);
            return;
        }

        var owner = Window.GetWindow(this);
        var enable = !entry.IsEnabled;
        var mode = SimulateMode.IsChecked == true ? ExecutionMode.Simulate : ExecutionMode.Apply;
        using var running = RunningChange.Begin();
        SetBusy(true);
        StatusText.Text = Text.Format(mode == ExecutionMode.Simulate ? TextKeys.RepairsSimulating : TextKeys.RepairsRunning, entry.Name);

        try
        {
            // The plan, the confirmation and the change run on a worker thread; then the list is read again.
            var (report, list) = await Task.Run(() =>
            {
                var safety = SafetyServices.CreateDefault();
                var planner = StartupPlanner.CreateDefault();
                var run = safety.CreateRunner(new WindowConfirmationPrompt(owner)).Run(planner.Plan([entry], enable), mode);
                return (run, planner.Read());
            });

            if (!report.WasCancelled)
            {
                _session.Runs.Add(report);
                _lastRun = report;
            }

            ShowList(list, keepScroll: true);
            StatusText.Text = Summary(entry, report);
        }
        catch (Exception ex)
        {
            StatusText.Text = Text.Format(TextKeys.RepairsFailed, entry.Name, ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>Draws a list that was read. Also used by the screenshots, with a list made up for them.</summary>
    internal void ShowList(StartupList list, bool keepScroll = false)
    {
        _itemButtons.Clear();
        var programs = list.Entries.Where(e => !e.IsTask).OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        var tasks = list.Entries.Where(e => e.IsTask).OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        if (list.Entries.Count == 0 && list.Problems.Count == 0 && _lastRun is null)
        {
            Result.ShowEmpty(Text.Get(TextKeys.StartupNone));
            StatusText.Text = string.Empty;
            return;
        }

        var elements = new List<UIElement>();
        if (_lastRun is not null)
        {
            var lastRun = new StackPanel();
            SectionCards.Fill(lastRun, new RepairsViewBuilder().Build([_lastRun]), summary: false);
            elements.Add(lastRun);
        }

        if (list.Problems.Count > 0)
        {
            elements.Add(ProblemsCard(list.Problems));
        }

        if (programs.Count > 0)
        {
            elements.Add(GroupCard(Text.Get(TextKeys.StartupGroupPrograms), programs));
        }

        if (tasks.Count > 0)
        {
            elements.Add(GroupCard(Text.Get(TextKeys.StartupGroupTasks), tasks));
        }

        Result.ShowElements(elements, keepScroll);
        StatusText.Text = Text.Format(TextKeys.StartupDone, programs.Count, tasks.Count);
    }

    private Border GroupCard(string title, List<StartupEntry> entries)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = $"{title} ({entries.Count})",
            Style = Res("CardTitle"),
            Margin = new Thickness(0, 0, 0, 4),
        });

        for (var i = 0; i < entries.Count; i++)
        {
            stack.Children.Add(Row(entries[i], first: i == 0));
        }

        return new Border { Style = Res("Card"), Margin = new Thickness(0, 0, 0, 12), Child = stack };
    }

    private Border Row(StartupEntry entry, bool first)
    {
        var details = new StackPanel();

        var header = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14 };
        header.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        header.Inlines.Add(new Run(entry.Name) { FontWeight = FontWeights.SemiBold });
        var state = new Run("   ● " + Text.Get(entry.IsEnabled ? TextKeys.StartupStateEnabled : TextKeys.StartupStateDisabled));
        state.SetResourceReference(TextElement.ForegroundProperty, entry.IsEnabled ? "GoodBrush" : "MutedTextBrush");
        header.Inlines.Add(state);
        details.Children.Add(header);

        // Commands and locations are long paths: one line each, shortened in the middle, whole text in the tooltip.
        details.Children.Add(OneLine(entry.Command.Length > 0 ? entry.Command : Text.Get(TextKeys.StartupNoCommand), new Thickness(0, 4, 0, 0)));
        details.Children.Add(OneLine(entry.Location, new Thickness(0, 2, 0, 0)));

        foreach (var note in StartupNotes.For(entry))
        {
            var block = Muted("! " + note, new Thickness(0, 4, 0, 0));
            if (StartupNotes.CanChange(entry))
            {
                // The only note on an item that can change is a warning about what turning it off costs.
                block.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
            }

            details.Children.Add(block);
        }

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(details);
        var button = ItemButton(entry);
        Grid.SetColumn(button, 1);
        grid.Children.Add(button);

        var row = new Border
        {
            BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0),
            Padding = new Thickness(0, first ? 8 : 12, 0, 4),
            Child = grid,
        };
        row.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
        return row;
    }

    private Button ItemButton(StartupEntry entry)
    {
        var label = Text.Get(entry.IsEnabled ? TextKeys.StartupDisable : TextKeys.StartupEnable);
        var button = new Button
        {
            Content = label,
            Style = Res("SecondaryButton"),
            Tag = entry,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(16, 0, 0, 0),
            MinWidth = 96,
        };

        // Every row has the same label, so a screen reader needs the name of the item too.
        AutomationProperties.SetName(button, $"{label}: {entry.Name}");

        if (WhyNot(entry) is { } reason)
        {
            button.IsEnabled = false;
            button.ToolTip = reason;
            ToolTipService.SetShowOnDisabled(button, true);
            AutomationProperties.SetHelpText(button, reason);
        }
        else
        {
            button.Click += OnItemClick;
            _itemButtons.Add(button);
        }

        return button;
    }

    // Why the button of an item does nothing, or null when it can be used.
    private string? WhyNot(StartupEntry entry)
    {
        if (entry.IsProtected)
        {
            return Text.Get(TextKeys.StartupReasonProtected);
        }

        if (entry.IsLocked)
        {
            return Text.Get(TextKeys.StartupReasonLocked);
        }

        return entry.NeedsAdministrator && !_administrator ? Text.Get(TextKeys.StartupNeedsAdmin) : null;
    }

    private static Border ProblemsCard(IReadOnlyList<string> problems)
    {
        var stack = new StackPanel();
        foreach (var problem in problems)
        {
            var block = new TextBlock { Text = "! " + problem, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
            block.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
            stack.Children.Add(block);
        }

        var card = new Border { Style = Res("Card"), Margin = new Thickness(0, 0, 0, 12), Child = stack };
        card.SetResourceReference(Border.BorderBrushProperty, "WarningBrush");
        return card;
    }

    private static string Summary(StartupEntry entry, RunReport report)
    {
        if (report.WasCancelled)
        {
            return Text.Format(TextKeys.RepairsCancelled, entry.Name);
        }

        if (report.Mode == ExecutionMode.Simulate)
        {
            return Text.Format(TextKeys.RepairsSimulationDone, entry.Name);
        }

        return Text.Format(
            TextKeys.RepairsDone,
            entry.Name,
            report.Count(ChangeOutcome.Applied),
            report.Count(ChangeOutcome.Blocked) + report.Count(ChangeOutcome.NotFound),
            report.Count(ChangeOutcome.Failed));
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        ReadButton.IsEnabled = !busy;
        RestartButton.IsEnabled = !busy;
        foreach (var button in _itemButtons)
        {
            button.IsEnabled = !busy;
        }
    }

    private void OnRestartClick(object sender, RoutedEventArgs e)
    {
        if (Elevation.RestartAsAdministrator() is { } problem)
        {
            StatusText.Text = Text.Format(TextKeys.RepairsRestartFailed, problem);
        }
    }

    private static Style Res(string key) => (Style)Application.Current.FindResource(key);

    private static TextBlock OneLine(string text, Thickness margin)
    {
        var shown = DisplayText.Shorten(text, 90);
        var block = Muted(shown, margin);
        block.TextWrapping = TextWrapping.NoWrap;
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        if (shown != text)
        {
            block.ToolTip = text;
            AutomationProperties.SetName(block, text);
        }

        return block;
    }

    private static TextBlock Muted(string text, Thickness margin) =>
        new() { Text = text, Style = Res("MutedText"), Margin = margin };
}
