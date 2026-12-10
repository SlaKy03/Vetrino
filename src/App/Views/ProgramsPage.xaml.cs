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
    private InstalledProgram? _selected;
    private DataGrid? _grid;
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

    private async void OnUninstallClick(object sender, RoutedEventArgs e)
    {
        if (_busy || _selected is not { } program)
        {
            return;
        }

        if (RunningChange.IsActive)
        {
            StatusText.Text = Text.Get(TextKeys.RepairsBusyWait);
            return;
        }

        var owner = Window.GetWindow(this);
        var mode = _session.Simulation ? ExecutionMode.Simulate : ExecutionMode.Apply;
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
        _selected = null;
        UpdateSelection();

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

    /// <summary>One line of the table: what is shown, and the program behind it.</summary>
    internal sealed record ProgramRow(
        InstalledProgram Program,
        string Name,
        string Version,
        string Publisher,
        string Installed,
        DateTime InstalledSort,
        string SizeText,
        long SizeSort,
        string Type,
        string Scope,
        ProgramRiskLevel Level,
        string Dot,
        string Restart,
        string RiskText);

    private ProgramRow ToRow(InstalledProgram p) => new(
        p,
        p.Name,
        p.Version,
        p.Publisher,
        p.InstallDate is { } d ? d.ToString("d", CultureInfo.CurrentCulture) : string.Empty,
        p.InstallDate is { } d2 ? d2.ToDateTime(TimeOnly.MinValue) : DateTime.MinValue,
        ProgramNotes.Size(p.SizeKilobytes, CultureInfo.CurrentCulture),
        p.SizeKilobytes ?? 0,
        p.IsWindowsInstaller ? "MSI" : "EXE",
        Text.Get(p.Scope switch
        {
            ProgramScope.Machine => TextKeys.ProgramsScopeMachine,
            ProgramScope.Machine32 => TextKeys.ProgramsScopeMachine32,
            _ => TextKeys.ProgramsScopeUser,
        }),
        ProgramRisk.Assess(p).Level,
        Mark(ProgramRisk.Assess(p).Level),
        ProgramRisk.Assess(p).RestartLikely ? "\u21BB" : string.Empty,
        RiskText(p));

    // A different shape for each level, so the colour is never the only sign: a dot when it is safe, a triangle
    // when care is needed, a cross when removing it is not advised.
    private static string Mark(ProgramRiskLevel level) => level switch
    {
        ProgramRiskLevel.Caution => "\u25B2",
        ProgramRiskLevel.Avoid => "\u2716",
        _ => "\u25CF",
    };

    // The sentence behind the coloured dot, plus the restart note when one is likely.
    private static string RiskText(InstalledProgram p)
    {
        var risk = ProgramRisk.Assess(p);
        var text = Text.Get(risk.ReasonKey);
        return risk.RestartLikely ? $"{text} {Text.Get(TextKeys.ProgramsRiskRestart)}" : text;
    }

    private DataGrid ListCard(List<InstalledProgram> programs)
    {
        var grid = new DataGrid
        {
            Style = Res("TableGrid"),
            ItemsSource = programs.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).Select(ToRow).ToList(),
        };

        void Column(string header, string path, string? sortPath = null, double width = 0)
        {
            var column = new DataGridTextColumn
            {
                Header = header,
                Binding = new System.Windows.Data.Binding(path),
                SortMemberPath = sortPath ?? path,
                Width = width > 0 ? new DataGridLength(width) : DataGridLength.Auto,
                ElementStyle = (Style)Application.Current.FindResource("WrapCell"),
            };
            grid.Columns.Add(column);
        }

        grid.Columns.Add(DotColumn(Text.Get(TextKeys.ProgramsColSafety)));
        Column(Text.Get(TextKeys.ProgramsColName), nameof(ProgramRow.Name), width: 164);
        Column(Text.Get(TextKeys.ProgramsColVersion), nameof(ProgramRow.Version), width: 100);
        Column(Text.Get(TextKeys.ProgramsColPublisher), nameof(ProgramRow.Publisher), width: 112);
        Column(Text.Get(TextKeys.ProgramsColInstalled), nameof(ProgramRow.Installed), nameof(ProgramRow.InstalledSort), 84);
        Column(Text.Get(TextKeys.ProgramsColSize), nameof(ProgramRow.SizeText), nameof(ProgramRow.SizeSort), 70);
        grid.Columns.Add(RestartColumn(Text.Get(TextKeys.ProgramsColRestart)));
        Column(Text.Get(TextKeys.ProgramsColScope), nameof(ProgramRow.Scope), width: 80);

        grid.SelectionChanged += (_, _) =>
        {
            _selected = (grid.SelectedItem as ProgramRow)?.Program;
            UpdateSelection();
        };

        // The page scrolls, not the table: pass the mouse wheel on to the scroll viewer around it.
        grid.PreviewMouseWheel += (_, e) =>
        {
            if (!e.Handled && grid.Parent is UIElement parent)
            {
                e.Handled = true;
                parent.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
                {
                    RoutedEvent = UIElement.MouseWheelEvent,
                    Source = grid,
                });
            }
        };

        _grid = grid;
        return grid;
    }

    // A coloured mark: green dot safe, orange triangle careful, red cross not advised. The tooltip says why.
    private static DataGridTextColumn DotColumn(string header)
    {
        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.FontSizeProperty, 16.0));
        style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding(nameof(ProgramRow.RiskText))));
        style.Setters.Add(new Setter(TextBlock.ForegroundProperty, new System.Windows.DynamicResourceExtension("GoodBrush")));
        foreach (var (level, brush) in new[] { (ProgramRiskLevel.Caution, "WarningBrush"), (ProgramRiskLevel.Avoid, "ErrorBrush") })
        {
            var trigger = new DataTrigger { Binding = new System.Windows.Data.Binding(nameof(ProgramRow.Level)), Value = level };
            trigger.Setters.Add(new Setter(TextBlock.ForegroundProperty, new System.Windows.DynamicResourceExtension(brush)));
            style.Triggers.Add(trigger);
        }

        return new DataGridTextColumn
        {
            Header = header,
            Binding = new System.Windows.Data.Binding(nameof(ProgramRow.Dot)),
            SortMemberPath = nameof(ProgramRow.Level),
            Width = new DataGridLength(46),
            ElementStyle = style,
        };
    }

    private static DataGridTextColumn RestartColumn(string header)
    {
        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.FontSizeProperty, 15.0));
        style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding(nameof(ProgramRow.RiskText))));
        return new DataGridTextColumn
        {
            Header = header,
            Binding = new System.Windows.Data.Binding(nameof(ProgramRow.Restart)),
            SortMemberPath = nameof(ProgramRow.Restart),
            Width = new DataGridLength(68),
            ElementStyle = style,
        };
    }

    // The button and the line next to it follow the selected row: why it cannot be removed, or what to know first.
    private void UpdateSelection()
    {
        if (_selected is not { } program)
        {
            UninstallButton.IsEnabled = false;
            SelectionText.Text = _loaded ? Text.Get(TextKeys.ProgramsSelectOne) : string.Empty;
            return;
        }

        var reason = WhyNot(program);
        UninstallButton.IsEnabled = reason is null && !_busy;
        SelectionText.Text = reason ?? RiskText(program);
        AutomationProperties.SetName(UninstallButton, $"{Text.Get(TextKeys.ProgramsUninstallSelected)}: {program.Name}");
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
        UpdateSelection();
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
