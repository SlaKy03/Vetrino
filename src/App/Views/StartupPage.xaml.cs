using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Startup;

namespace Vetrino.App.Views;

/// <summary>
/// Startup page: programs that start with Windows and scheduled tasks that are not part of Windows, in one
/// table with a filter. One button turns the selected item off, or back on. Reading and changes run on a worker
/// thread; a real change asks for confirmation first, and the list is read again afterwards.
/// </summary>
public partial class StartupPage : UserControl
{
    private readonly bool _administrator = RepairEnvironment.FromSystem().IsAdministrator;
    private SessionState _session = new();
    private StartupList _list = StartupList.Empty;
    private StartupEntry? _selected;
    private RunReport? _lastRun;
    private bool _loaded;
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

    private void OnFilterChanged(object sender, TextChangedEventArgs e)
    {
        if (_loaded && !_busy)
        {
            ShowList(_list);
        }
    }

    private async void OnSwitchClick(object sender, RoutedEventArgs e)
    {
        if (_busy || _selected is not { } entry || WhyNot(entry) is not null)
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
        var mode = _session.Simulation ? ExecutionMode.Simulate : ExecutionMode.Apply;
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
        // The selected item stays selected while the filter changes and after it is turned off or on,
        // so turning it back is one click away. It is found again by its id: the list may have been read again.
        var keep = _selected?.Id;
        _list = list;
        _loaded = true;
        _selected = null;
        UpdateSelection();

        if (list.Entries.Count == 0 && list.Problems.Count == 0 && _lastRun is null)
        {
            Result.ShowEmpty(Text.Get(TextKeys.StartupNone));
            StatusText.Text = string.Empty;
            return;
        }

        var filter = FilterBox.Text.Trim();
        var shown = list.Entries
            .Where(e => filter.Length == 0
                || e.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
                || e.Command.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
            // Programs first, then tasks; by name inside each group.
            .OrderBy(e => e.IsTask)
            .ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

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

        if (shown.Count > 0)
        {
            elements.Add(Table(shown, keep));
        }
        else if (list.Entries.Count > 0)
        {
            elements.Add(new TextBlock { Text = Text.Get(TextKeys.StartupNoMatch), Style = Res("MutedText"), Margin = new Thickness(0, 8, 0, 0) });
        }

        Result.ShowElements(elements, keepScroll);
        var programs = list.Entries.Count(e => !e.IsTask);
        StatusText.Text = filter.Length == 0
            ? Text.Format(TextKeys.StartupDone, programs, list.Entries.Count - programs)
            : Text.Format(TextKeys.StartupDoneFiltered, shown.Count, list.Entries.Count);
    }

    /// <summary>One line of the table: what is shown, and the item behind it.</summary>
    internal sealed record StartupRow(
        StartupEntry Entry,
        string Dot,
        string State,
        string Name,
        string Type,
        string Scope,
        string Command,
        string Details,
        StartupNoteKind NoteKind,
        string NoteMark,
        string Note);

    private static StartupRow ToRow(StartupEntry e)
    {
        var command = e.Command.Length > 0 ? e.Command : Text.Get(TextKeys.StartupNoCommand);
        var notes = string.Join(Environment.NewLine, StartupNotes.For(e));
        var details = notes.Length > 0
            ? $"{command}{Environment.NewLine}{e.Location}{Environment.NewLine}{notes}"
            : $"{command}{Environment.NewLine}{e.Location}";
        return new StartupRow(
            e,
            "\u25CF",
            Text.Get(e.IsEnabled ? TextKeys.StartupStateEnabled : TextKeys.StartupStateDisabled),
            e.Name,
            Text.Get(e.IsTask ? TextKeys.StartupTypeTask : TextKeys.StartupTypeProgram),
            Text.Get(e.IsMachineWide ? TextKeys.ProgramsScopeMachine : TextKeys.ProgramsScopeUser),
            DisplayText.Shorten(command, 70),
            details,
            StartupNotes.Kind(e),
            NoteMark(StartupNotes.Kind(e)),
            notes);
    }

    // An icon for the note, so the items to think twice about stand out in the list: a warning for updaters,
    // a shield for Windows security, a lock for items Task Manager greys out.
    private static string NoteMark(StartupNoteKind kind) => kind switch
    {
        StartupNoteKind.Updater => "\uE7BA",
        StartupNoteKind.Protected => "\uEA18",
        StartupNoteKind.Locked => "\uE72E",
        _ => string.Empty,
    };

    private DataGrid Table(List<StartupEntry> entries, string? selectedId)
    {
        var rows = entries.Select(ToRow).ToList();
        var grid = new DataGrid
        {
            Style = Res("TableGrid"),
            ItemsSource = rows,
        };

        // The command column takes the room that is left, so the table never needs to scroll sideways.
        ScrollViewer.SetHorizontalScrollBarVisibility(grid, ScrollBarVisibility.Disabled);

        // Every cell shows the whole command, where it was found and any note in its tooltip.
        var cellStyle = new Style(typeof(DataGridCell), Res("GridCell"));
        cellStyle.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding(nameof(StartupRow.Details))));
        grid.CellStyle = cellStyle;

        void Column(string header, string path, double width, bool wrap = true)
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = header,
                Binding = new System.Windows.Data.Binding(path),
                Width = width > 0 ? new DataGridLength(width) : new DataGridLength(1, DataGridLengthUnitType.Star),
                ElementStyle = wrap ? Res("WrapCell") : NoWrap(),
            });
        }

        grid.Columns.Add(StateColumn(Text.Get(TextKeys.StartupColState)));
        grid.Columns.Add(NoteColumn(Text.Get(TextKeys.StartupColNote)));
        Column(Text.Get(TextKeys.StartupColName), nameof(StartupRow.Name), 170);
        Column(Text.Get(TextKeys.StartupColType), nameof(StartupRow.Type), 130);
        Column(Text.Get(TextKeys.ProgramsColScope), nameof(StartupRow.Scope), 90);
        Column(Text.Get(TextKeys.StartupColCommand), nameof(StartupRow.Command), 0, wrap: false);

        grid.SelectionChanged += (_, _) =>
        {
            _selected = (grid.SelectedItem as StartupRow)?.Entry;
            UpdateSelection();
        };

        if (selectedId is not null && rows.FirstOrDefault(r => r.Entry.Id == selectedId) is { } again)
        {
            grid.SelectedItem = again;
            _selected = again.Entry;
            UpdateSelection();
        }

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

        return grid;
    }

    // A coloured dot and the word On or Off: the colour is never the only sign.
    private static DataGridTemplateColumn StateColumn(string header)
    {
        var panel = new FrameworkElementFactory(typeof(StackPanel));
        panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

        var dot = new FrameworkElementFactory(typeof(TextBlock), "Dot");
        dot.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(StartupRow.Dot)));
        dot.SetValue(TextBlock.MarginProperty, new Thickness(0, 0, 6, 0));
        panel.AppendChild(dot);

        var word = new FrameworkElementFactory(typeof(TextBlock));
        word.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(StartupRow.State)));
        panel.AppendChild(word);

        var template = new DataTemplate { VisualTree = panel };
        var on = new DataTrigger
        {
            Binding = new System.Windows.Data.Binding($"{nameof(StartupRow.Entry)}.{nameof(StartupEntry.IsEnabled)}"),
            Value = true,
        };
        on.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("GoodBrush"), "Dot"));
        var off = new DataTrigger
        {
            Binding = new System.Windows.Data.Binding($"{nameof(StartupRow.Entry)}.{nameof(StartupEntry.IsEnabled)}"),
            Value = false,
        };
        off.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("MutedTextBrush"), "Dot"));
        template.Triggers.Add(on);
        template.Triggers.Add(off);

        return new DataGridTemplateColumn
        {
            Header = header,
            CellTemplate = template,
            SortMemberPath = nameof(StartupRow.State),
            Width = new DataGridLength(76),
        };
    }

    // The note as an icon: orange for an updater, muted for items that are never changed. The text of the
    // note is its tooltip and its spoken name, and it is also shown next to the button when the row is selected.
    private static DataGridTextColumn NoteColumn(string header)
    {
        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.FontFamilyProperty, new System.Windows.Media.FontFamily(RepairIcons.FontFamily)));
        style.Setters.Add(new Setter(TextBlock.FontSizeProperty, 15.0));
        style.Setters.Add(new Setter(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center));
        style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding(nameof(StartupRow.Note))));
        style.Setters.Add(new Setter(AutomationProperties.NameProperty, new System.Windows.Data.Binding(nameof(StartupRow.Note))));
        style.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("MutedTextBrush")));
        var updater = new DataTrigger { Binding = new System.Windows.Data.Binding(nameof(StartupRow.NoteKind)), Value = StartupNoteKind.Updater };
        updater.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("WarningBrush")));
        style.Triggers.Add(updater);

        // No note: no tooltip of its own, so the cell's tooltip with the whole command shows instead.
        var none = new DataTrigger { Binding = new System.Windows.Data.Binding(nameof(StartupRow.NoteKind)), Value = StartupNoteKind.None };
        none.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, null));
        style.Triggers.Add(none);

        return new DataGridTextColumn
        {
            Header = header,
            Binding = new System.Windows.Data.Binding(nameof(StartupRow.NoteMark)),
            SortMemberPath = nameof(StartupRow.NoteKind),
            Width = new DataGridLength(52),
            ElementStyle = style,
        };
    }

    private static Style NoWrap()
    {
        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.NoWrap));
        style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        return style;
    }

    // The button and the line next to it follow the selected row: why it cannot change, or what to know first.
    private void UpdateSelection()
    {
        if (_selected is not { } entry)
        {
            SwitchButton.IsEnabled = false;
            SwitchText.Text = Text.Get(TextKeys.StartupDisable);
            SelectionText.Text = _loaded ? Text.Get(TextKeys.StartupSelectOne) : string.Empty;
            SelectionText.ClearValue(TextBlock.ForegroundProperty);
            return;
        }

        var label = Text.Get(entry.IsEnabled ? TextKeys.StartupDisable : TextKeys.StartupEnable);
        var reason = WhyNot(entry);
        SwitchText.Text = label;
        SwitchButton.IsEnabled = reason is null && !_busy;
        AutomationProperties.SetName(SwitchButton, $"{label}: {entry.Name}");

        var note = StartupNotes.For(entry).FirstOrDefault();
        SelectionText.Text = reason ?? note ?? Text.Get(TextKeys.StartupSelectedFine);
        if (reason is null && note is not null)
        {
            // The only note on an item that can change is a warning about what turning it off costs.
            SelectionText.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
        }
        else
        {
            SelectionText.ClearValue(TextBlock.ForegroundProperty);
        }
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

    private static TextBlock Muted(string text, Thickness margin) =>
        new() { Text = text, Style = Res("MutedText"), Margin = margin };
}
