using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Vetrino.Core.Events;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;

namespace Vetrino.App.Views;

/// <summary>Event log page: reads the Windows logs in the background and explains what they show.</summary>
public partial class EventsPage : UserControl
{
    private static readonly int[] PeriodChoices = [7, 30, 90];

    private SessionState _session = new();
    private EventDiagnosis? _diagnosis;
    private Border? _detailCard;
    private ContentControl? _listHost;
    private EventFilterChoice? _filter;
    private DataGrid? _table;
    private IReadOnlyList<EventTableRow> _rows = [];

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
            Result.ShowError(Text.Format(TextKeys.EventsScanFailed, ex.Message));
        }
        finally
        {
            ScanButton.IsEnabled = true;
            PeriodPanel.IsEnabled = true;
        }
    }

    private void OnFilterChanged(object sender, TextChangedEventArgs e) => ShowList();

    private void OnViewerClick(object sender, RoutedEventArgs e) => Open("eventvwr.msc", null);

    private void OnReliabilityClick(object sender, RoutedEventArgs e) => Open("perfmon.exe", "/rel");

    private void OnMinidumpsClick(object sender, RoutedEventArgs e)
    {
        var folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump");
        if (!System.IO.Directory.Exists(folder))
        {
            StatusText.Text = Text.Get(TextKeys.EventsNoMinidumps);
            return;
        }

        Open("explorer.exe", folder);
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

    /// <summary>
    /// Draws a diagnosis: a filter per kind of problem found, the kinds with nothing found in one line, then the
    /// table and the card of the selected line. Also used by the screenshots, with a diagnosis made up for them.
    /// </summary>
    internal void ShowDiagnosis(EventDiagnosis diagnosis)
    {
        _diagnosis = diagnosis;
        var builder = new EventsTableBuilder();
        var elements = new List<UIElement>();

        foreach (var problem in diagnosis.Problems)
        {
            var warning = new TextBlock
            {
                Text = "! " + Text.Format(TextKeys.EventsProblemValue, problem),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
            };
            warning.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
            elements.Add(warning);
        }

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

            elements.Add(panel);
        }

        var nothing = builder.NothingFound(diagnosis);
        if (nothing.Length > 0)
        {
            var good = new TextBlock { Text = "✓ " + nothing, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
            good.SetResourceReference(TextBlock.ForegroundProperty, "GoodBrush");
            elements.Add(good);
        }

        _listHost = new ContentControl { Focusable = false };
        elements.Add(_listHost);
        Result.ShowElements(elements);
        ShowList();
    }

    // Redraws the table and the card for the chosen filter and the typed text, keeping the rest of the page.
    private void ShowList()
    {
        if (_diagnosis is not { } diagnosis || _listHost is null)
        {
            return;
        }

        var filter = _filter ?? new EventFilterChoice(null, false, string.Empty);
        var rows = new EventsTableBuilder().Rows(diagnosis).Where(r => filter.Matches(r, FilterBox.Text)).ToList();
        if (rows.Count == 0)
        {
            _detailCard = null;
            _listHost.Content = new TextBlock
            {
                Text = Text.Get(TextKeys.EventsNoProblemsValue),
                Style = (Style)Application.Current.FindResource("MutedText"),
                Margin = new Thickness(0, 4, 0, 0),
            };
            return;
        }

        var table = Table(rows);
        _table = table;
        _rows = rows;
        _detailCard = new Border { Style = (Style)Application.Current.FindResource("Card"), Padding = new Thickness(18, 14, 18, 14) };
        AutomationProperties.SetLiveSetting(_detailCard, AutomationLiveSetting.Polite);

        // Wide window: table on the left, card on the right, so the steps are visible without scrolling.
        // Narrow window: the card goes under the table.
        var layout = new Grid();
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.Children.Add(table);
        layout.Children.Add(_detailCard);
        void Arrange()
        {
            var wide = layout.ActualWidth >= 1150;
            Grid.SetColumn(_detailCard, wide ? 1 : 0);
            Grid.SetRow(_detailCard, wide ? 0 : 1);
            Grid.SetColumnSpan(_detailCard, wide ? 1 : 2);
            Grid.SetColumnSpan(table, wide ? 1 : 2);
            _detailCard.Margin = wide ? new Thickness(16, 0, 0, 12) : new Thickness(0, 12, 0, 12);
            _detailCard.VerticalAlignment = VerticalAlignment.Top;
        }

        layout.SizeChanged += (_, _) => Arrange();
        Arrange();
        _listHost.Content = layout;

        // Start with no line selected: the card shows the steps for every problem, so nothing has to be picked first.
        table.SelectedIndex = -1;
        ShowAdvice(null);
    }

    /// <summary>Selects a line of the table, as a click would; -1 clears the selection and brings back the summary. Used by the screenshots.</summary>
    internal void SelectLine(int index)
    {
        if (_table is not null)
        {
            _table.SelectedIndex = index;
        }
    }

    private DataGrid Table(List<EventTableRow> rows)
    {
        var grid = new DataGrid { Style = (Style)Application.Current.FindResource("TableGrid"), ItemsSource = rows };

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

        // The likely cause is in the card of the selected line: only blue screens have one, so a column would stay empty.

        grid.SelectionChanged += (_, _) =>
        {
            ShowAdvice(grid.SelectedItem as EventTableRow);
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

        return grid;
    }

    /// <summary>
    /// The card for the selected line: what the problem is, how often it happened, what it means and what to do.
    /// Without a selected line it shows the steps for every problem in the table, without repeats. Steps that Vetrino
    /// can run have a tick box; the button runs the ticked ones, in the order of the list.
    /// </summary>
    internal void ShowAdvice(EventTableRow? row)
    {
        if (_detailCard is null)
        {
            return;
        }

        var builder = new EventsTableBuilder();
        if (row is null)
        {
            var all = builder.AllAdvice(_rows);
            ShowCard(
                Text.Get(TextKeys.EventsAllTitle),
                builder.AllSeen(_rows),
                Text.Get(all.Count > 0 ? TextKeys.EventsAllIntro : TextKeys.EventsAllNoSteps),
                all,
                builder.AllCopyText(_rows),
                showBack: false);
            return;
        }

        ShowCard(
            $"{row.Kind}: {row.Name}",
            builder.Seen(row),
            row.Explanation,
            builder.Advice(row),
            builder.CopyText(row),
            showBack: true);
    }

    private void ShowCard(string cardTitle, string seen, string? explanation, IReadOnlyList<AdviceLine> lines, string copyText, bool showBack)
    {
        if (_detailCard is null)
        {
            return;
        }

        _detailCard.Visibility = Visibility.Visible;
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
        if (showBack)
        {
            // Back to the steps for every problem: the selection is cleared and the card redraws itself.
            var back = new Button
            {
                Content = Text.Get(TextKeys.EventsAllBack),
                Style = (Style)Application.Current.FindResource("SecondaryButton"),
                Margin = new Thickness(8, 0, 0, 0),
            };
            back.Click += (_, _) =>
            {
                if (_table is not null)
                {
                    _table.SelectedIndex = -1;
                    _table.Focus();
                }
            };
            buttons.Children.Add(back);
        }

        buttons.Children.Add(copied);
        inner.Children.Add(buttons);

        _detailCard.Child = inner;
    }
}
