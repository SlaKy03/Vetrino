using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Vetrino.Core.Cleanup;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Settings;

namespace Vetrino.App.Views;

/// <summary>
/// Cleanup page: Analyze measures every place that can be cleaned, one row each with a tick box and the space it
/// takes; Simulate and Clean up run the plan for the ticked rows. Places removed without a backup start unticked.
/// The result is a summary only: every file, backup and error is in the activity log, one click away.
/// </summary>
public partial class CleanupPage : UserControl
{
    private readonly Dictionary<CleanupArea, CheckBox> _ticks = [];
    private SessionState _session = new();
    private CleanupScan? _scan;
    private const long BigBackupsBytes = 2L * 1024 * 1024 * 1024;

    private bool _busy;
    private BackupSummary? _backups;
    private bool _showingKeep;

    public CleanupPage()
    {
        InitializeComponent();
        foreach (var days in BackupRetentionSetting.Choices)
        {
            var choice = new RadioButton
            {
                Content = Text.Format(TextKeys.EventsDaysChoice, days),
                Tag = days,
                GroupName = "BackupKeepDays",
                Style = Res("SegmentButton"),
            };
            choice.Checked += OnKeepChecked;
            KeepPanel.Children.Add(choice);
        }

        ShowBackups(new BackupSummary(string.Empty, 0, 0, 0, 0, BackupStore.DefaultKeepDays));        AdminBanner.Visibility = RepairEnvironment.FromSystem().IsAdministrator ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void Attach(SessionState session) => _session = session;

    /// <summary>Raised when the user asks to see the details of the last cleanup in the activity log.</summary>
    public event EventHandler? ActivityRequested;

    private void OnOpenActivityClick(object sender, RoutedEventArgs e) => ActivityRequested?.Invoke(this, EventArgs.Empty);

    private async void OnAnalyzeClick(object sender, RoutedEventArgs e) => await AnalyzeAsync();

    /// <summary>Measures every place again. Reads only.</summary>
    internal async Task AnalyzeAsync()
    {
        if (_busy)
        {
            return;
        }

        SetBusy(true);
        StatusText.Text = Text.Get(TextKeys.CleanupAnalyzing);
        try
        {
            var (scan, backups) = await Task.Run(() =>
            {
                var safety = SafetyServices.CreateDefault();
                return (CleanupPlanner.CreateDefault(safety).Scan(), safety.Backups.Summary());
            });
            ShowBackups(backups);
            ShowScan(scan);
        }
        catch (Exception ex)
        {
            StatusText.Text = Text.Format(TextKeys.CleanupAnalyzeFailed, ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>Draws the backups card. Also used by the screenshots.</summary>
    internal void ShowBackups(BackupSummary summary)
    {
        _backups = summary;
        BackupsSummaryText.Text = summary.Days == 0
            ? Text.Get(TextKeys.CleanupBackupsNone)
            : Text.Format(
                TextKeys.CleanupBackupsSummary,
                ByteSize.Format(summary.Bytes, CultureInfo.CurrentCulture),
                summary.Days.ToString("N0", CultureInfo.CurrentCulture),
                ByteSize.Format(summary.ExpiredBytes, CultureInfo.CurrentCulture));
        BackupsBigText.Visibility = summary.Bytes >= BigBackupsBytes ? Visibility.Visible : Visibility.Collapsed;
        OpenBackupsButton.IsEnabled = summary.Folder.Length > 0 && System.IO.Directory.Exists(summary.Folder);

        _showingKeep = true;
        foreach (var choice in KeepPanel.Children.OfType<RadioButton>())
        {
            choice.IsChecked = choice.Tag is int days && days == summary.KeepDays;
        }

        _showingKeep = false;
    }

    // The days are saved at once; the expired backups are then measured again with the new number.
    private async void OnKeepChecked(object sender, RoutedEventArgs e)
    {
        if (_showingKeep || sender is not RadioButton { Tag: int days })
        {
            return;
        }

        BackupRetentionSetting.Save(days, BackupRetentionSetting.PathIn(SafetyServices.DefaultDataDirectory));
        await AnalyzeAsync();
    }

    private void OnOpenBackupsClick(object sender, RoutedEventArgs e)
    {
        if (_backups is not { Folder.Length: > 0 } backups)
        {
            return;
        }

        try
        {
            // The folder is opened by Explorer itself; nothing is run from it.
            var start = new ProcessStartInfo(RepairEnvironment.FromSystem().ExplorerPath) { UseShellExecute = false };
            start.ArgumentList.Add(backups.Folder);
            Process.Start(start)?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            StatusText.Text = Text.Format(TextKeys.CleanupBackupsOpenFailed, ex.Message);
        }
    }

    /// <summary>Draws an analysis. Also used by the screenshots, with one made up for them.</summary>
    internal void ShowScan(CleanupScan scan)
    {
        // Keep what the user ticked when the same place can still be cleaned after a new analysis.
        var ticked = _ticks.Where(t => t.Value.IsChecked == true).Select(t => t.Key).ToHashSet();
        var first = _scan is null;
        _scan = scan;
        _ticks.Clear();

        var list = new StackPanel();
        foreach (var area in scan.Areas)
        {
            list.Children.Add(Row(area, first ? area.CanClean && area.Info.KeepsBackup : ticked.Contains(area.Area) && area.CanClean, list.Children.Count == 0));
        }

        AreasPanel.Children.Clear();
        AreasPanel.Children.Add(new Border { Style = Res("Card"), Padding = new Thickness(20, 2, 20, 2), Child = list });
        StatusText.Text = FreeableText(scan);
        UpdateSelection();
    }

    // Tick box, icon, name with what it removes and whether it is backed up, and the space on the right.
    private FrameworkElement Row(CleanupAreaScan area, bool isChecked, bool isFirst)
    {
        var info = area.Info;
        var tick = new CheckBox
        {
            Style = Res("TickBox"),
            IsChecked = isChecked,
            IsEnabled = area.CanClean && !_busy,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 3, 14, 0),
        };
        AutomationProperties.SetName(tick, Text.Format(TextKeys.CleanupTickName, info.Title, SizeText(area), BackupText(info)));
        tick.Checked += OnTickChanged;
        tick.Unchecked += OnTickChanged;
        _ticks[area.Area] = tick;

        var icon = new TextBlock
        {
            Text = Glyph(area.Area),
            FontFamily = new FontFamily(RepairIcons.FontFamily),
            FontSize = 20,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 14, 0),
        };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        Grid.SetColumn(icon, 1);

        var text = new StackPanel();
        Grid.SetColumn(text, 2);
        text.Children.Add(new TextBlock { Text = info.Title, Style = Res("CardTitle"), TextWrapping = TextWrapping.Wrap });
        text.Children.Add(Muted(info.Description, new Thickness(0, 4, 0, 0)));

        var backup = Muted(BackupText(info), new Thickness(0, 4, 0, 0));
        backup.FontWeight = FontWeights.SemiBold;
        backup.SetResourceReference(TextBlock.ForegroundProperty, info.KeepsBackup ? "GoodBrush" : "WarningBrush");
        text.Children.Add(backup);

        if (area.Problem is { } problem)
        {
            var block = Muted("! " + problem, new Thickness(0, 4, 0, 0));
            block.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
            text.Children.Add(block);
        }

        var size = new StackPanel { Margin = new Thickness(20, 0, 0, 0), MinWidth = 110 };
        Grid.SetColumn(size, 3);
        var bytes = new TextBlock
        {
            Text = area.Problem is not null ? "–" : SizeText(area),
            Style = Res("CardTitle"),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        size.Children.Add(bytes);
        if (area.Problem is null && area.Items > 0)
        {
            size.Children.Add(new TextBlock
            {
                Text = Text.Format(TextKeys.CleanupItemCount, area.Items.ToString("N0", CultureInfo.CurrentCulture)),
                Style = Res("MutedText"),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 2, 0, 0),
            });
        }

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(tick);
        row.Children.Add(icon);
        row.Children.Add(text);
        row.Children.Add(size);

        var cell = new Border
        {
            Padding = new Thickness(0, 14, 0, 14),
            BorderThickness = new Thickness(0, isFirst ? 0 : 1, 0, 0),
            Child = row,
        };
        cell.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
        return cell;
    }

    private static string FreeableText(CleanupScan scan) =>
        Text.Format(TextKeys.CleanupFreeable, ByteSize.Format(scan.FreeableBytes, CultureInfo.CurrentCulture));

    private static string SizeText(CleanupAreaScan area) =>
        area.Problem ?? (area.Items == 0 ? Text.Get(TextKeys.CleanupNothing) : ByteSize.Format(area.Bytes, CultureInfo.CurrentCulture));

    private static string BackupText(CleanupAreaInfo info) =>
        Text.Get(info.KeepsBackup ? TextKeys.CleanupKeepsBackup : TextKeys.CleanupNoBackup);

    private static string Glyph(CleanupArea area) => area switch
    {
        CleanupArea.UserTemp => "",
        CleanupArea.WindowsTemp => "",
        CleanupArea.UpdateDownloads => "",
        CleanupArea.RecycleBin => "",
        CleanupArea.OldBackups => "",
        _ => "",
    };

    private void OnTickChanged(object sender, RoutedEventArgs e) => UpdateSelection();

    private List<CleanupArea> Selected() =>
        [.. _ticks.Where(t => t.Value.IsChecked == true && t.Value.IsEnabled).Select(t => t.Key)];

    private void UpdateSelection()
    {
        var selected = Selected();
        var any = selected.Count > 0 && !_busy;
        SimulateButton.IsEnabled = any;
        RunButton.IsEnabled = any;

        if (_scan is null)
        {
            SelectionText.Text = string.Empty;
            return;
        }

        // Temporary files go to a backup zip first, so their space is not free yet: say so instead of promising it.
        var size = ByteSize.Format(selected.Sum(a => _scan.Get(a).Bytes), CultureInfo.CurrentCulture);
        SelectionText.Text = selected.Count == 0
            ? Text.Get(TextKeys.CleanupNothingSelected)
            : Text.Format(selected.Any(a => CleanupCatalog.Get(a).KeepsBackup) ? TextKeys.CleanupSelectedWithBackup : TextKeys.CleanupSelected, size);
    }

    private async void OnSimulateClick(object sender, RoutedEventArgs e) => await CleanAsync(ExecutionMode.Simulate);

    private async void OnRunClick(object sender, RoutedEventArgs e) => await CleanAsync(ExecutionMode.Apply);

    private async Task CleanAsync(ExecutionMode mode)
    {
        var areas = Selected();
        if (_busy || areas.Count == 0)
        {
            return;
        }

        if (RunningChange.IsActive)
        {
            StatusText.Text = Text.Get(TextKeys.RepairsBusyWait);
            return;
        }

        // The title bar switch wins over the button: with it on, even Clean up only simulates.
        if (_session.Simulation)
        {
            mode = ExecutionMode.Simulate;
        }

        var owner = Window.GetWindow(this);
        using var running = RunningChange.Begin();
        SetBusy(true);
        ResultCard.Visibility = Visibility.Collapsed;
        StatusText.Text = Text.Get(mode == ExecutionMode.Simulate ? TextKeys.CleanupSimulating : TextKeys.CleanupRunning);
        ScrollToStatus();

        try
        {
            // Planning, confirmation and the deletions run on a worker thread; after a real cleanup the places are
            // measured again, so the sizes shown are true.
            var (report, before, scan, backups) = await Task.Run(() =>
            {
                var safety = SafetyServices.CreateDefault();
                var planner = CleanupPlanner.CreateDefault(safety);

                // A real cleanup is measured just before and after, so the result says how much was removed.
                var measuredBefore = mode == ExecutionMode.Apply ? planner.Scan() : null;
                var run = safety.CreateRunner(new WindowConfirmationPrompt(owner)).Run(planner.Plan(areas), mode);
                var measured = mode == ExecutionMode.Apply && !run.WasCancelled;
                return (run, measuredBefore, measured ? planner.Scan() : null, measured ? safety.Backups.Summary() : null);
            });

            if (scan is not null)
            {
                ShowScan(scan);
            }

            if (backups is not null)
            {
                ShowBackups(backups);
            }

            if (report.WasCancelled)
            {
                StatusText.Text = Summary(report);
            }
            else
            {
                _session.Runs.Add(report);
                ShowResult(report, before is not null && scan is not null ? CleanupScan.Removed(before, scan, areas) : null);
                StatusText.Text = _scan is null ? string.Empty : FreeableText(_scan);
            }

            ScrollToStatus();
        }
        catch (Exception ex)
        {
            StatusText.Text = Text.Format(TextKeys.CleanupFailed, ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>Shows the summary card of a finished run. Also used by the screenshots.</summary>
    internal void ShowResult(RunReport report, long? removedBytes = null)
    {
        var simulated = report.Mode == ExecutionMode.Simulate;
        var problems = report.HasFailures || report.Count(ChangeOutcome.Blocked) > 0;

        // Check mark when all went well, warning sign when something failed or was refused, info sign for a simulation.
        ResultIcon.Text = simulated ? "\uE946" : problems ? "\uE7BA" : "\uE73E";
        ResultIcon.SetResourceReference(
            TextBlock.ForegroundProperty, simulated ? "AccentBrush" : problems ? "WarningBrush" : "GoodBrush");
        ResultText.Text = Summary(report, removedBytes);
        ResultCard.Visibility = Visibility.Visible;
    }

    internal static string Summary(RunReport report, long? removedBytes = null)
    {
        if (report.WasCancelled)
        {
            return Text.Get(TextKeys.CleanupCancelled);
        }

        var skipped = Number(report.Count(ChangeOutcome.Blocked) + report.Count(ChangeOutcome.NotFound));
        if (report.Mode == ExecutionMode.Simulate)
        {
            return Text.Format(TextKeys.CleanupSimulationCount, Number(report.Count(ChangeOutcome.Simulated)), skipped);
        }

        var failed = Number(report.Count(ChangeOutcome.Failed));
        return removedBytes is { } removed
            ? Text.Format(TextKeys.CleanupDoneRemoved, ByteSize.Format(removed, CultureInfo.CurrentCulture), skipped, failed)
            : Text.Format(TextKeys.CleanupDone, Number(report.Count(ChangeOutcome.Applied)), skipped, failed);
    }

    private static string Number(int value) => value.ToString("N0", CultureInfo.CurrentCulture);

    // The result appears below the list: once a cleanup starts or ends, scroll so the status line is at the top,
    // with the progress or the summary right below it.
    private void ScrollToStatus() =>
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

    private void SetBusy(bool busy)
    {
        _busy = busy;
        AnalyzeButton.IsEnabled = !busy;
        RestartButton.IsEnabled = !busy;
        KeepPanel.IsEnabled = !busy;
        RunningCard.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (area, tick) in _ticks)
        {
            tick.IsEnabled = !busy && _scan?.Get(area).CanClean == true;
        }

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
