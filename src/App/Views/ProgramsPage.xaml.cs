using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using Vetrino.Core.Localization;
using Vetrino.Core.Programs;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.App.Views;

/// <summary>
/// Programs page: the installed programs, a filter, and an Uninstall button per program. The uninstaller
/// opens its own window; afterwards the list is read again, and a folder the program left behind is offered
/// for deletion with its own confirmation. A real change always asks first and is logged.
/// </summary>
public partial class ProgramsPage : UserControl
{
    private readonly bool _administrator = RepairEnvironment.FromSystem().IsAdministrator;
    private readonly List<Button> _itemButtons = [];
    private SessionState _session = new();
    private ProgramList _list = ProgramList.Empty;
    private List<RunReport> _lastRuns = [];
    private bool _loaded;
    private bool _busy;

    public ProgramsPage()
    {
        InitializeComponent();
        AdminBanner.Visibility = _administrator ? Visibility.Collapsed : Visibility.Visible;
        Result.ShowEmpty(Text.Get(TextKeys.ProgramsEmpty));
    }

    internal void Attach(SessionState session) => _session = session;

    private async void OnReadClick(object? sender, EventArgs e) => await ReadAsync();

    /// <summary>Reads the installed programs in the background. Also used when the window opens.</summary>
    internal async Task ReadAsync()
    {
        if (_busy)
        {
            return;
        }

        SetBusy(true);
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Get(TextKeys.ProgramsLoading));

        try
        {
            var list = await Task.Run(() => ProgramPlanner.CreateDefault().Read());
            _lastRuns = [];
            ShowList(list);
        }
        catch (Exception ex)
        {
            Result.ShowError(Text.Format(TextKeys.ProgramsFailed, ex.Message));
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void OnFilterChanged(object sender, TextChangedEventArgs e)
    {
        if (_loaded && !_busy)
        {
            ShowList(_list);
        }
    }

    private async void OnItemClick(object sender, RoutedEventArgs e)
    {
        if (_busy || ((Button)sender).Tag is not InstalledProgram program)
        {
            return;
        }

        if (RunningChange.IsActive)
        {
            StatusText.Text = Text.Get(TextKeys.RepairsBusyWait);
            return;
        }

        var owner = Window.GetWindow(this);
        var mode = SimulateMode.IsChecked == true ? ExecutionMode.Simulate : ExecutionMode.Apply;
        using var running = RunningChange.Begin();
        SetBusy(true);
        StatusText.Text = Text.Format(mode == ExecutionMode.Simulate ? TextKeys.RepairsSimulating : TextKeys.RepairsRunning, program.Name);

        try
        {
            // The plan, the confirmation, the uninstaller and the leftovers run on a worker thread; then the list is read again.
            var (reports, list) = await Task.Run(() =>
            {
                var safety = SafetyServices.CreateDefault();
                var planner = ProgramPlanner.CreateDefault();
                var prompt = new WindowConfirmationPrompt(owner);
                var runs = new List<RunReport> { safety.CreateRunner(prompt).Run(planner.PlanUninstall(program), mode) };

                // Only after a real removal, and with a plan and confirmation of its own.
                if (mode == ExecutionMode.Apply
                    && runs[0].Count(ChangeOutcome.Applied) == 1
                    && planner.FindLeftovers(program) is { Count: > 0 } leftovers)
                {
                    runs.Add(safety.CreateRunner(prompt).Run(planner.PlanLeftovers(program, leftovers, safety.Deleter), ExecutionMode.Apply));
                }

                return (runs, planner.Read());
            });

            var done = reports.Where(r => !r.WasCancelled).ToList();
            _session.Runs.AddRange(done);
            _lastRuns = done;
            ShowList(list, keepScroll: true);
            StatusText.Text = Summary(program, reports);
        }
        catch (Exception ex)
        {
            StatusText.Text = Text.Format(TextKeys.RepairsFailed, program.Name, ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>Draws a list that was read. Also used by the screenshots, with a list made up for them.</summary>
    internal void ShowList(ProgramList list, bool keepScroll = false)
    {
        _list = list;
        _loaded = true;
        _itemButtons.Clear();

        var filter = FilterBox.Text.Trim();
        var shown = list.Programs
            .Where(p => filter.Length == 0
                || p.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
                || p.Publisher.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        if (list.Programs.Count == 0 && list.Problems.Count == 0 && _lastRuns.Count == 0)
        {
            Result.ShowEmpty(Text.Get(TextKeys.ProgramsNone));
            StatusText.Text = string.Empty;
            return;
        }

        var elements = new List<UIElement>();
        if (_lastRuns.Count > 0)
        {
            var lastRun = new StackPanel();
            SectionCards.Fill(lastRun, new RepairsViewBuilder().Build(_lastRuns), summary: false);
            elements.Add(lastRun);
        }

        if (list.Problems.Count > 0)
        {
            elements.Add(ProblemsCard(list.Problems));
        }

        if (shown.Count > 0)
        {
            elements.Add(ListCard(shown));
        }
        else if (list.Programs.Count > 0)
        {
            elements.Add(new TextBlock { Text = Text.Get(TextKeys.ProgramsNoMatch), Style = Res("MutedText"), Margin = new Thickness(0, 8, 0, 0) });
        }

        Result.ShowElements(elements, keepScroll);
        StatusText.Text = filter.Length == 0
            ? Text.Format(TextKeys.ProgramsDone, list.Programs.Count)
            : Text.Format(TextKeys.ProgramsDoneFiltered, shown.Count, list.Programs.Count);
    }

    private Border ListCard(List<InstalledProgram> programs)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = $"{Text.Get(TextKeys.ProgramsTitle)} ({programs.Count})",
            Style = Res("CardTitle"),
            Margin = new Thickness(0, 0, 0, 4),
        });

        for (var i = 0; i < programs.Count; i++)
        {
            stack.Children.Add(Row(programs[i], first: i == 0));
        }

        return new Border { Style = Res("Card"), Margin = new Thickness(0, 0, 0, 12), Child = stack };
    }

    private Border Row(InstalledProgram program, bool first)
    {
        var details = new StackPanel();

        var header = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14 };
        header.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        header.Inlines.Add(new Run(program.Name) { FontWeight = FontWeights.SemiBold });
        if (program.Version.Length > 0)
        {
            var version = new Run("   " + program.Version);
            version.SetResourceReference(TextElement.ForegroundProperty, "MutedTextBrush");
            header.Inlines.Add(version);
        }

        details.Children.Add(header);

        var facts = new List<string>();
        if (program.Publisher.Length > 0)
        {
            facts.Add(program.Publisher);
        }

        if (program.InstallDate is { } date)
        {
            facts.Add(Text.Format(TextKeys.ProgramsInstalledOn, date.ToString("d", CultureInfo.CurrentCulture)));
        }

        if (ProgramNotes.Size(program.SizeKilobytes, CultureInfo.CurrentCulture) is { Length: > 0 } size)
        {
            facts.Add(size);
        }

        if (facts.Count > 0)
        {
            details.Children.Add(Muted(string.Join(", ", facts), new Thickness(0, 4, 0, 0)));
        }

        if (program.InstallLocation.Length > 0)
        {
            details.Children.Add(OneLine(program.InstallLocation, new Thickness(0, 2, 0, 0)));
        }

        foreach (var note in ProgramNotes.For(program))
        {
            var block = Muted("! " + note, new Thickness(0, 4, 0, 0));
            if (CanChange(program))
            {
                // The only note on a program that can be removed warns about a shared runtime.
                block.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
            }

            details.Children.Add(block);
        }

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(details);
        var button = ItemButton(program);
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

    private static bool CanChange(InstalledProgram program) =>
        !program.IsProtected && !program.NoRemove && program.Uninstaller is not null;

    private Button ItemButton(InstalledProgram program)
    {
        var label = Text.Get(TextKeys.ProgramsUninstall);
        var button = new Button
        {
            Content = label,
            Style = Res("SecondaryButton"),
            Tag = program,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(16, 0, 0, 0),
            MinWidth = 96,
        };

        // Every row has the same label, so a screen reader needs the name of the program too.
        AutomationProperties.SetName(button, $"{label}: {program.Name}");

        if (WhyNot(program) is { } reason)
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

    // Why the button of a program does nothing, or null when it can be used.
    private string? WhyNot(InstalledProgram program)
    {
        if (program.IsProtected)
        {
            return Text.Get(TextKeys.ProgramsReasonProtected);
        }

        if (program.NoRemove)
        {
            return Text.Get(TextKeys.ProgramsReasonNoRemove);
        }

        if (program.Uninstaller is null)
        {
            return Text.Get(TextKeys.ProgramsNoUninstallerShort);
        }

        return program.IsMachineWide && !_administrator ? Text.Get(TextKeys.ProgramsNeedsAdmin) : null;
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

    private static string Summary(InstalledProgram program, IReadOnlyList<RunReport> reports)
    {
        var first = reports[0];
        if (first.WasCancelled)
        {
            return Text.Format(TextKeys.RepairsCancelled, program.Name);
        }

        if (first.Mode == ExecutionMode.Simulate)
        {
            return Text.Format(TextKeys.RepairsSimulationDone, program.Name);
        }

        return Text.Format(
            TextKeys.RepairsDone,
            program.Name,
            reports.Sum(r => r.Count(ChangeOutcome.Applied)),
            reports.Sum(r => r.Count(ChangeOutcome.Blocked) + r.Count(ChangeOutcome.NotFound)),
            reports.Sum(r => r.Count(ChangeOutcome.Failed)));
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
