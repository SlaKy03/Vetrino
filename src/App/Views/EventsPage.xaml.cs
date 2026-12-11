using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Vetrino.Core.Events;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Repairs;

namespace Vetrino.App.Views;

/// <summary>Event log page: reads the Windows logs in the background and explains what they show.</summary>
public partial class EventsPage : UserControl
{
    private static readonly int[] PeriodChoices = [7, 30, 90];

    private SessionState _session = new();
    // The widest the cards of the Solutions and Details tabs grow, so a line of text stays easy to read on a wide window.
    private const double CardMaxWidth = 900;

    private EventDiagnosis? _diagnosis;
    private ContentControl? _listHost;
    private EventFilterChoice? _filter;
    private DataGrid? _table;
    private IReadOnlyList<EventTableRow> _rows = [];

    // The line selected in the table: the Details tab describes it, whichever tab is open.
    private EventTableRow? _selected;

    public EventsPage()
    {
        InitializeComponent();

        foreach (var days in PeriodChoices)
        {
            PeriodPanel.Children.Add(new RadioButton
            {
                Content = Text.Format(TextKeys.EventsDaysChoice, days),
                Tag = days,
                GroupName = "Period",
                IsChecked = days == EventAnalyzer.DefaultDays,
                Style = (Style)Application.Current.FindResource("SegmentButton"),
            });
        }

        Result.ShowEmpty(Text.Get(TextKeys.EventsEmpty));
    }

    /// <summary>Raised when the user asks to run the repairs of the "What to do" panel.</summary>
    internal event EventHandler<IReadOnlyList<Vetrino.Core.Repairs.RepairId>>? RepairsRequested;

    internal void Attach(SessionState session) => _session = session;

    private async void OnScanClick(object? sender, EventArgs e) => await RefreshAsync();

    /// <summary>Reads the logs in the background. Also used when the window opens.</summary>
    internal async Task RefreshAsync()
    {
        if (!ScanButton.IsEnabled)
        {
            return;
        }

        var days = PeriodPanel.Children.OfType<RadioButton>()
            .Where(r => r.IsChecked == true && r.Tag is int)
            .Select(r => (int)r.Tag)
            .DefaultIfEmpty(EventAnalyzer.DefaultDays)
            .First();

        ScanButton.IsEnabled = false;
        PeriodPanel.IsEnabled = false;
        StatusText.Text = string.Empty;
        ShowResults(false);
        Result.ShowLoading(Text.Format(TextKeys.EventsScanning, days));

        try
        {
            // Reading the logs can take a while, so it runs on a worker thread.
            var diagnosis = await Task.Run(() => EventAnalyzer.Collect(EventSources.CreateDefault(), days));
            _session.Events = diagnosis;
            ShowDiagnosis(diagnosis);

            var problems = diagnosis.Findings.Count + diagnosis.Problems.Count + diagnosis.Recurring.Count;
            StatusText.Text = Text.Format(TextKeys.EventsDone, problems);
        }
        catch (Exception ex)
        {
            StatusText.Text = string.Empty;
            ShowResults(false);
            Result.ShowError(Text.Format(TextKeys.EventsScanFailed, ex.Message));
        }
        finally
        {
            ScanButton.IsEnabled = true;
            PeriodPanel.IsEnabled = true;
        }
    }

    private void OnFilterChanged(object sender, TextChangedEventArgs e) => ShowList();

    private void OnViewerClick(object sender, RoutedEventArgs e) => Open(RepairEnvironment.FromSystem().SystemToolPath("eventvwr.msc"), null);

    private void OnReliabilityClick(object sender, RoutedEventArgs e) => Open(RepairEnvironment.FromSystem().SystemToolPath("perfmon.exe"), "/rel");

    private void OnMinidumpsClick(object sender, RoutedEventArgs e)
    {
        var folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump");
        if (!System.IO.Directory.Exists(folder))
        {
            StatusText.Text = Text.Get(TextKeys.EventsNoMinidumps);
            return;
        }

        Open(RepairEnvironment.FromSystem().ExplorerPath, folder);
    }

    // Opens a Windows tool or a folder; Vetrino does not wait for it and changes nothing.
    private void Open(string file, string? argument)
    {
        try
        {
            var start = new ProcessStartInfo(file) { UseShellExecute = true };
            if (argument is not null)
            {
                start.ArgumentList.Add(argument);
            }

            Process.Start(start)?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            StatusText.Text = Text.Format(TextKeys.EventsOpenFailed, ex.Message);
        }
    }

    // The tabs and the states (not run yet, working, failed) take turns in the same place.
    private void ShowResults(bool results)
    {
        Results.Visibility = results ? Visibility.Visible : Visibility.Collapsed;
        Result.Visibility = results ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    /// Draws a diagnosis in three tabs: a filter per kind of problem found and the table, the steps for every line
    /// of the table, and the description of the selected line. Problems of the scan itself stay above the tabs.
    /// Also used by the screenshots, with a diagnosis made up for them.
    /// </summary>
    internal void ShowDiagnosis(EventDiagnosis diagnosis)
    {
        _diagnosis = diagnosis;
        var builder = new EventsTableBuilder();

        WarningsPanel.Children.Clear();
        foreach (var problem in diagnosis.Problems)
        {
            var warning = new TextBlock
            {
                Text = "! " + Text.Format(TextKeys.EventsProblemValue, problem),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
            };
            warning.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
            WarningsPanel.Children.Add(warning);
        }

        ProblemsPanel.Children.Clear();
        var filters = builder.Filters(diagnosis);
        _filter = filters[0];
        if (filters.Count > 1)
        {
            var panel = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            foreach (var filter in filters)
            {
                var choice = new RadioButton
                {
                    Content = filter.Label,
                    GroupName = "EventsFilter",
                    IsChecked = filter.IsAll,
                    Style = (Style)Application.Current.FindResource("SegmentButton"),
                    Margin = new Thickness(0, 0, 8, 8),
                };
                choice.Checked += (_, _) =>
                {
                    _filter = filter;
                    ShowList();
                };
                panel.Children.Add(choice);
            }

            ProblemsPanel.Children.Add(panel);
        }

        var nothing = builder.NothingFound(diagnosis);
        if (nothing.Length > 0)
        {
            var good = new TextBlock { Text = "✓ " + nothing, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
            good.SetResourceReference(TextBlock.ForegroundProperty, "GoodBrush");
            ProblemsPanel.Children.Add(good);
        }

        _listHost = new ContentControl { Focusable = false };
        ProblemsPanel.Children.Add(_listHost);

        // A new scan opens on the problems, from the top.
        Tabs.SelectedItem = ProblemsTab;
        ProblemsScroll.ScrollToHome();
        SolutionsScroll.ScrollToHome();
        DetailsScroll.ScrollToHome();
        ShowResults(true);
        ShowList();
    }

    // Redraws the table and the two tabs that depend on it, for the chosen filter and the typed text.
    private void ShowList()
    {
        if (_diagnosis is not { } diagnosis || _listHost is null)
        {
            return;
        }

        var builder = new EventsTableBuilder();
        var filter = _filter ?? new EventFilterChoice(null, false, string.Empty);
        var rows = builder.Rows(diagnosis).Where(r => filter.Matches(r, FilterBox.Text)).ToList();
        _rows = rows;
        ProblemsTab.Header = Text.Format(TextKeys.EventsTabProblems, rows.Count);

        if (rows.Count == 0)
        {
            _table = null;
            _selected = null;
            _listHost.Content = Muted(Text.Get(TextKeys.EventsNoProblemsValue));
        }
        else
        {
            var table = Table(rows);
            _table = table;
            _listHost.Content = table;

            // Keeps the line that was selected when it is still in the table; otherwise the first one is selected,
            // so the Details tab always has a problem to describe.
            table.SelectedIndex = builder.SelectedIndex(rows, _selected);
        }

        ShowSolutions();
        ShowDetails();
    }

    /// <summary>Selects a line of the table, as a click would; -1 clears the selection. Used by the screenshots.</summary>
    internal void SelectLine(int index)
    {
        if (_table is not null)
        {
            _table.SelectedIndex = index;
        }
    }

    private DataGrid Table(List<EventTableRow> rows)
    {
        var grid = new DataGrid
        {
            Style = (Style)Application.Current.FindResource("TableGrid"),
            ItemsSource = rows,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        AutomationProperties.SetName(grid, Text.Get(TextKeys.EventsTableName));

        void Column(string header, string path, string? sortPath, double width)
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = header,
                Binding = new System.Windows.Data.Binding(path) { StringFormat = path == nameof(EventTableRow.Last) ? "g" : null },
                SortMemberPath = sortPath ?? path,
                Width = new DataGridLength(width),
                ElementStyle = (Style)Application.Current.FindResource("WrapCell"),
            });
        }

        Column(Text.Get(TextKeys.EventsColKind), nameof(EventTableRow.Kind), null, 170);
        Column(Text.Get(TextKeys.EventsColDetail), nameof(EventTableRow.Name), null, 260);
        Column(Text.Get(TextKeys.EventsColCount), nameof(EventTableRow.Count), null, 64);
        Column(Text.Get(TextKeys.EventsColLast), nameof(EventTableRow.Last), null, 150);

        // The likely cause is in the Details tab: only blue screens have one, so a column would stay empty.

        grid.SelectionChanged += (_, _) =>
        {
            _selected = grid.SelectedItem as EventTableRow;
            ShowDetails();
        };

        // The tab scrolls, not the table: pass the mouse wheel on to the scroll viewer around it.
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

    /// <summary>
    /// The Solutions tab: the steps for every line of the table, each one once, in the order to do them. Steps that
    /// Vetrino can run have a tick box; the button runs the ticked ones, in the order of the list. It is built again
    /// only when the table changes, so the ticks stay while the user looks at the other tabs.
    /// </summary>
    private void ShowSolutions()
    {
        var builder = new EventsTableBuilder();
        var all = builder.AllAdvice(_rows);
        SolutionsTab.Header = Text.Format(TextKeys.EventsTabSolutions, all.Count);

        SolutionsPanel.Children.Clear();
        if (_rows.Count == 0)
        {
            SolutionsPanel.Children.Add(Muted(Text.Get(TextKeys.EventsNoProblemsValue)));
            return;
        }

        SolutionsPanel.Children.Add(Card(
            Text.Get(TextKeys.EventsAllTitle),
            builder.AllSeen(_rows),
            string.Empty,
            Text.Get(all.Count > 0 ? TextKeys.EventsAllIntro : TextKeys.EventsAllNoSteps),
            all,
            builder.AllCopyText(_rows)));
    }

    /// <summary>The Details tab: what the selected line is, how often and when, the likely cause and what it means.</summary>
    private void ShowDetails()
    {
        DetailsPanel.Children.Clear();
        if (_selected is not { } row)
        {
            DetailsPanel.Children.Add(Muted(Text.Get(_rows.Count == 0 ? TextKeys.EventsNoProblemsValue : TextKeys.EventsSelectRow)));
            return;
        }

        var builder = new EventsTableBuilder();
        var detail = builder.Detail(row);
        DetailsPanel.Children.Add(Card(detail.Title, detail.Seen, detail.Cause, detail.Explanation, [], builder.CopyText(row)));
    }

    private static TextBlock Muted(string text) => new()
    {
        Text = text,
        Style = (Style)Application.Current.FindResource("MutedText"),
        Margin = new Thickness(0, 4, 0, 0),
    };

    private Border Card(string cardTitle, string seen, string cause, string? explanation, IReadOnlyList<AdviceLine> lines, string copyText)
    {
        var card = new Border
        {
            Style = (Style)Application.Current.FindResource("Card"),
            Padding = new Thickness(18, 14, 18, 14),
            MaxWidth = CardMaxWidth,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 12),
        };

        var inner = new StackPanel();
        var title = new TextBlock
        {
            Text = cardTitle,
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.FindResource("CardTitle"),
        };
        inner.Children.Add(title);
        inner.Children.Add(new TextBlock
        {
            Text = seen,
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.FindResource("MutedText"),
            Margin = new Thickness(0, 2, 0, 8),
        });

        if (!string.IsNullOrWhiteSpace(cause))
        {
            var causeText = new TextBlock { Text = cause, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
            causeText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            inner.Children.Add(causeText);
        }

        if (!string.IsNullOrWhiteSpace(explanation))
        {
            var explanationText = new TextBlock { Text = explanation, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
            explanationText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            inner.Children.Add(explanationText);
        }

        var ticks = new List<(CheckBox Box, Vetrino.Core.Repairs.RepairId Repair)>();
        if (lines.Count > 0)
        {
            var adviceTitle = new TextBlock { Text = Text.Get(TextKeys.AdviceTitle), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) };
            adviceTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            inner.Children.Add(adviceTitle);
            inner.Children.Add(new TextBlock
            {
                Text = Text.Get(lines.Any(l => l.Repair is not null) ? TextKeys.AdviceTickHint : TextKeys.AdviceNote),
                TextWrapping = TextWrapping.Wrap,
                Style = (Style)Application.Current.FindResource("MutedText"),
                Margin = new Thickness(0, 0, 0, 8),
            });

            foreach (var line in lines)
            {
                var grid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var number = new TextBlock { Text = line.Number.ToString(CultureInfo.CurrentCulture) + ".", VerticalAlignment = VerticalAlignment.Top };
                var text = new TextBlock { Text = line.Text, TextWrapping = TextWrapping.Wrap };
                number.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                Grid.SetColumn(number, 1);
                Grid.SetColumn(text, 2);
                grid.Children.Add(number);
                grid.Children.Add(text);

                if (line.Repair is { } repair)
                {
                    var box = new CheckBox
                    {
                        IsChecked = true,
                        Style = (Style)Application.Current.FindResource("TickBox"),
                        VerticalAlignment = VerticalAlignment.Top,
                    };
                    AutomationProperties.SetName(box, line.Text);
                    grid.Children.Add(box);
                    ticks.Add((box, repair));

                    // Clicking the text ticks the box too, as with a normal check box label.
                    text.Cursor = System.Windows.Input.Cursors.Hand;
                    text.MouseLeftButtonUp += (_, _) => box.IsChecked = box.IsChecked != true;
                }
                else
                {
                    // Steps for the user: muted, so the ones Vetrino can run stand out.
                    text.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
                    number.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
                }

                inner.Children.Add(grid);
            }
        }

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var copied = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Style = (Style)Application.Current.FindResource("MutedText") };
        AutomationProperties.SetLiveSetting(copied, AutomationLiveSetting.Polite);

        if (ticks.Count > 0)
        {
            var run = new Button { Style = (Style)Application.Current.FindResource("PrimaryButton"), Margin = new Thickness(0, 0, 8, 0) };
            void Update()
            {
                var count = ticks.Count(t => t.Box.IsChecked == true);
                run.Content = Text.Format(TextKeys.AdviceRunSelected, count);
                run.IsEnabled = count > 0;
            }

            foreach (var (box, _) in ticks)
            {
                box.Checked += (_, _) => Update();
                box.Unchecked += (_, _) => Update();
            }

            Update();
            run.Click += (_, _) => RepairsRequested?.Invoke(this, ticks.Where(t => t.Box.IsChecked == true).Select(t => t.Repair).ToList());
            buttons.Children.Add(run);
        }

        var copy = new Button { Content = Text.Get(TextKeys.AdviceCopy), Style = (Style)Application.Current.FindResource("SecondaryButton") };
        copy.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(copyText);
                copied.Text = Text.Get(TextKeys.AdviceCopied);
            }
            catch (System.Runtime.InteropServices.COMException ex)
            {
                // Another program can hold the clipboard for a moment.
                copied.Text = Text.Format(TextKeys.AdviceCopyFailed, ex.Message);
            }
        };
        buttons.Children.Add(copy);

        buttons.Children.Add(copied);
        inner.Children.Add(buttons);

        card.Child = inner;
        return card;
    }
}
