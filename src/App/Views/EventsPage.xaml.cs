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
    private TextBlock? _explanation;
    private StackPanel? _advicePanel;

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

    private void OnFilterChanged(object sender, TextChangedEventArgs e)
    {
        if (_diagnosis is { } diagnosis)
        {
            ShowDiagnosis(diagnosis);
        }
    }

    /// <summary>
    /// Draws a diagnosis: one tile per kind of problem, then a table with a line per finding and, under it,
    /// what the selected line means. Also used by the screenshots, with a diagnosis made up for them.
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

        elements.Add(DashboardCards.BuildTiles(builder.Tiles(diagnosis)));

        var filter = FilterBox.Text.Trim();
        var rows = builder.Rows(diagnosis)
            .Where(r => filter.Length == 0
                || r.Kind.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
                || r.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
            .ToList();

        if (rows.Count > 0)
        {
            elements.Add(new TextBlock
            {
                Text = Text.Get(TextKeys.EventsTableTitle),
                Style = (Style)Application.Current.FindResource("CardTitle"),
                Margin = new Thickness(0, 4, 0, 8),
            });
            elements.Add(Table(rows));
            _explanation = new TextBlock
            {
                Text = Text.Get(TextKeys.EventsSelectRow),
                TextWrapping = TextWrapping.Wrap,
                Style = (Style)Application.Current.FindResource("MutedText"),
                Margin = new Thickness(0, 0, 0, 12),
            };
            AutomationProperties.SetLiveSetting(_explanation, AutomationLiveSetting.Polite);
            elements.Add(_explanation);
            _advicePanel = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 12) };
            elements.Add(_advicePanel);
        }
        else
        {
            var none = new TextBlock
            {
                Text = Text.Get(TextKeys.EventsNoProblemsValue),
                Style = (Style)Application.Current.FindResource("MutedText"),
                Margin = new Thickness(0, 4, 0, 0),
            };
            elements.Add(none);
        }

        Result.ShowElements(elements);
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

        Column(Text.Get(TextKeys.EventsColKind), nameof(EventTableRow.Kind), null, 150);
        Column(Text.Get(TextKeys.EventsColDetail), nameof(EventTableRow.Name), null, 190);
        Column(Text.Get(TextKeys.EventsColCount), nameof(EventTableRow.Count), null, 56);
        Column(Text.Get(TextKeys.EventsColLast), nameof(EventTableRow.Last), null, 130);
        Column(Text.Get(TextKeys.EventsColCause), nameof(EventTableRow.Cause), null, 170);

        grid.SelectionChanged += (_, _) =>
        {
            if (_explanation is not null)
            {
                _explanation.Text = grid.SelectedItem is EventTableRow row ? row.Explanation : Text.Get(TextKeys.EventsSelectRow);
            }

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

    /// <summary>The "What to do" card for the selected line: numbered steps, with a button where Vetrino can do the step.</summary>
    internal void ShowAdvice(EventTableRow? row)
    {
        if (_advicePanel is null)
        {
            return;
        }

        _advicePanel.Children.Clear();
        var lines = row is null ? [] : new EventsTableBuilder().Advice(row);
        _advicePanel.Visibility = lines.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (lines.Count == 0)
        {
            return;
        }

        var inner = new StackPanel();
        inner.Children.Add(new TextBlock { Text = Text.Get(TextKeys.AdviceTitle), Style = (Style)Application.Current.FindResource("CardTitle") });
        var note = new TextBlock
        {
            Text = Text.Get(TextKeys.AdviceNote),
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.FindResource("MutedText"),
            Margin = new Thickness(0, 2, 0, 8),
        };
        inner.Children.Add(note);

        foreach (var line in lines)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var number = new TextBlock { Text = line.Number.ToString(CultureInfo.CurrentCulture) + ".", VerticalAlignment = VerticalAlignment.Top };
            var text = new TextBlock { Text = line.Text, TextWrapping = TextWrapping.Wrap };
            number.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            Grid.SetColumn(text, 1);
            grid.Children.Add(number);
            grid.Children.Add(text);
            inner.Children.Add(grid);
        }

        // One button for all the steps Vetrino can do, in the order of the list; each still asks for confirmation.
        var repairs = lines.Where(l => l.Repair is not null).ToList();
        if (repairs.Count > 0)
        {
            var ids = repairs.Select(l => l.Repair!.Value).ToList();
            var numbers = string.Join(", ", repairs.Select(l => l.Number.ToString(CultureInfo.CurrentCulture)));
            var button = new Button
            {
                Content = Text.Format(TextKeys.AdviceRunRepairs, numbers),
                Style = (Style)Application.Current.FindResource("PrimaryButton"),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 6, 0, 0),
            };
            button.Click += (_, _) => RepairsRequested?.Invoke(this, ids);
            inner.Children.Add(button);
        }

        _advicePanel.Children.Add(new Border { Style = (Style)Application.Current.FindResource("Card"), Child = inner });
    }
}
