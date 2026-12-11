using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Vetrino.Core.Background;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Profiles;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.App.Views;

/// <summary>
/// User profiles page: the Windows profiles of this PC with the size of each folder and when it was last used, in
/// one table. Selected profiles can be deleted (never the account): Windows removes the folder and its registry
/// entries together, after the same simulation, confirmation and log as every other change. Reading, measuring
/// and deleting run on a worker thread. The window reads the profiles once when it opens (gently, last of all the
/// pages), so the table is usually there when the page is opened.
/// </summary>
public partial class ProfilesPage : UserControl
{
    private const int UnusedDays = 180;

    private readonly bool _administrator = RepairEnvironment.FromSystem().IsAdministrator;
    private SessionState _session = new();
    private ProfileList _list = ProfileList.Empty;
    private DataGrid? _grid;
    private bool _loaded;
    private bool _busy;

    // While the folders are measured: the rows shown, and how many folders there are and are done.
    private ObservableCollection<ProfileRow>? _measuringRows;
    private int _toMeasure;
    private int _measuredCount;

    // True from the moment the window shows the page as loading until the first read starts, so a read the user
    // starts first is never repeated by the one made when the window opened.
    private bool _queued;

    public ProfilesPage()
    {
        InitializeComponent();
        AdminBanner.Visibility = _administrator ? Visibility.Collapsed : Visibility.Visible;
        SelectUnusedText.Text = Text.Format(TextKeys.ProfilesSelectUnused, UnusedDays);
        Result.ShowEmpty(Text.Get(TextKeys.ProfilesEmpty));
    }

    internal void Attach(SessionState session) => _session = session;

    private async void OnReadClick(object? sender, EventArgs e) => await ReadAsync();

    /// <summary>Reads the profiles in the background. Also used by F5.</summary>
    internal Task ReadAsync() => ReadAsync(gentle: false, CancellationToken.None);

    /// <summary>
    /// Shows the page as loading while it waits for its turn in the reads made when the window opens. The page is
    /// not busy yet: the Read button works and starts the read at once.
    /// </summary>
    internal void ShowQueued()
    {
        _queued = true;
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Get(TextKeys.ProfilesLoading));
    }

    /// <summary>
    /// The read made when the window opens, one of several that run one after the other. Folders are measured
    /// gently (few at once, low priority) and the read stops when <paramref name="cancellation"/> is cancelled.
    /// It does nothing when the page was read already.
    /// </summary>
    internal async Task PreloadAsync(CancellationToken cancellation)
    {
        if (_queued)
        {
            await ReadAsync(gentle: true, cancellation);
        }
    }

    private async Task ReadAsync(bool gentle, CancellationToken cancellation)
    {
        if (_busy)
        {
            return;
        }

        _queued = false;
        SetBusy(true);
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Get(TextKeys.ProfilesLoading));

        try
        {
            // The read of the Read button runs on the pool as fast as it can; the one made at start runs on a thread of
            // its own at a low priority, and does not keep the program open.
            // The list is shown as soon as it is read; each size follows when its folder is measured.
            var progress = Progress();
            var list = gentle
                ? await BackgroundWork.Run(token => ProfilePlanner.CreateDefault().Read(progress with { Gentle = true, Cancellation = token }), cancellation)
                : await Task.Run(() => ProfilePlanner.CreateDefault().Read(progress));
            ShowList(list);
        }
        catch (OperationCanceledException)
        {
            // The window is closing: nothing to show.
        }
        catch (Exception ex)
        {
            Result.ShowError(Text.Format(TextKeys.ProfilesFailed, ex.Message));
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void OnSelectUnusedClick(object sender, RoutedEventArgs e)
    {
        if (_grid is null)
        {
            return;
        }

        var unused = ProfilePlanner.CreateDefault().FindUnused(_list, UnusedDays).Select(p => p.Sid).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _grid.SelectedItems.Clear();
        foreach (var row in _grid.Items.OfType<ProfileRow>().Where(r => unused.Contains(r.Profile.Sid)))
        {
            _grid.SelectedItems.Add(row);
        }
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e) => await RunAsync(repair: false);

    private async void OnRepairClick(object sender, RoutedEventArgs e) => await RunAsync(repair: true);

    private async Task RunAsync(bool repair)
    {
        var chosen = repair ? SelectedLeftovers() : SelectedProfiles();
        if (_busy || chosen.Count == 0)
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
        StatusText.Text = Text.Format(mode == ExecutionMode.Simulate ? TextKeys.RepairsSimulating : TextKeys.RepairsRunning, Text.Get(repair ? TextKeys.ProfilesRepairPlanTitle : TextKeys.ProfilesPlanTitle));

        try
        {
            // The plan, the confirmation and the deletion run on a worker thread; then the list is read again.
            var (report, list) = await Task.Run(() =>
            {
                var safety = SafetyServices.CreateDefault();
                var planner = ProfilePlanner.CreateDefault();
                var plan = repair ? planner.PlanRepair(chosen, safety.Backups) : planner.PlanDelete(chosen);
                var run = safety.CreateRunner(new WindowConfirmationPrompt(owner)).Run(plan, mode);
                return (run, planner.Read());
            });

            if (!report.WasCancelled)
            {
                _session.Runs.Add(report);
            }

            ShowList(list);
            StatusText.Text = Summary(report, repair);
        }
        catch (Exception ex)
        {
            StatusText.Text = Text.Format(TextKeys.ProfilesDeleteFailed, ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private static string Summary(RunReport report, bool repair) =>
        report.WasCancelled ? Text.Get(TextKeys.ProfilesDeleteCancelled)
        : report.Mode == ExecutionMode.Simulate ? Text.Get(TextKeys.ProfilesDeleteSimulated)
        : Text.Format(
            repair ? TextKeys.ProfilesRepairDone : TextKeys.ProfilesDeleteDone,
            report.Count(ChangeOutcome.Applied),
            report.Count(ChangeOutcome.Blocked) + report.Count(ChangeOutcome.NotFound),
            report.Count(ChangeOutcome.Failed));

    // The callbacks come from the reading threads: both are handed to the window's thread, in the order they came.
    private ProfileReadOptions Progress()
    {
        var dispatcher = Dispatcher;
        return new ProfileReadOptions
        {
            Listed = list => dispatcher.InvokeAsync(() => ShowMeasuring(list)),
            Measured = profile => dispatcher.InvokeAsync(() => ShowMeasured(profile)),
        };
    }

    /// <summary>The list before its folders are measured: readable and selectable, with "Measuring…" for the sizes.</summary>
    internal void ShowMeasuring(ProfileList list)
    {
        _measuringRows = new ObservableCollection<ProfileRow>(ProfileRow.Build(list, measuring: true));
        _toMeasure = list.Users.Count(p => p.FolderExists);
        _measuredCount = 0;
        _loaded = false;
        Draw(list, _measuringRows);
        ShowMeasuringStatus();
    }

    private void ShowMeasured(UserProfile profile)
    {
        if (_measuringRows is null)
        {
            return;
        }

        var index = _measuringRows.ToList().FindIndex(r => r.Profile.Sid.Equals(profile.Sid, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            return;
        }

        // Replacing the row keeps it selected only if it is selected again.
        var selected = _grid?.SelectedItems.Contains(_measuringRows[index]) == true;
        _measuringRows[index] = ProfileRow.For(profile, System.Globalization.CultureInfo.CurrentCulture, measuring: true);
        if (selected)
        {
            _grid?.SelectedItems.Add(_measuringRows[index]);
        }

        _measuredCount++;
        ShowMeasuringStatus();
    }

    private void ShowMeasuringStatus() =>
        StatusText.Text = Text.Format(TextKeys.ProfilesMeasuring, Math.Min(_measuredCount, _toMeasure), _toMeasure);

    /// <summary>Draws a list that was read. Also used by the screenshots, with a list made up for them.</summary>
    internal void ShowList(ProfileList list)
    {
        // What was selected while the sizes came in stays selected.
        var selected = _grid is null
            ? []
            : _grid.SelectedItems.OfType<ProfileRow>().Select(r => r.Profile.Sid).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _measuringRows = null;
        var rows = ProfileRow.Build(list);
        if (!Draw(list, rows))
        {
            _loaded = true;
            StatusText.Text = string.Empty;
            UpdateSelection();
            return;
        }

        _loaded = true;
        foreach (var row in rows.Where(r => selected.Contains(r.Profile.Sid)))
        {
            _grid!.SelectedItems.Add(row);
        }

        var hidden = list.Profiles.Count - list.Users.Count;
        var summary = Text.Format(TextKeys.ProfilesDone, rows.Count, ByteSize.Format(list.TotalBytes));
        StatusText.Text = hidden > 0 ? $"{summary} {Text.Format(TextKeys.ProfilesServiceHidden, hidden)}" : summary;
        UpdateSelection();
    }

    // The problems and the table; false when there is nothing at all to show (then the page says so).
    private bool Draw(ProfileList list, IReadOnlyList<ProfileRow> rows)
    {
        _list = list;
        _grid = null;
        var elements = new List<UIElement>();
        foreach (var problem in list.Problems)
        {
            elements.Add(new TextBlock { Text = problem, Style = Res("MutedText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) });
        }

        if (rows.Count > 0)
        {
            elements.Add(Table(rows));
        }
        else if (elements.Count == 0)
        {
            Result.ShowEmpty(Text.Get(TextKeys.ProfilesNone));
            return false;
        }

        Result.ShowElements(elements);
        UpdateSelection();
        return true;
    }

    private DataGrid Table(IReadOnlyList<ProfileRow> rows)
    {
        var grid = new DataGrid
        {
            Style = Res("TableGrid"),
            ItemsSource = rows,
            IsReadOnly = true,
            SelectionMode = DataGridSelectionMode.Extended,
        };

        void Column(string header, string path, string? sortPath = null, double width = 0)
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = header,
                Binding = new System.Windows.Data.Binding(path),
                SortMemberPath = sortPath ?? path,
                Width = width > 0 ? new DataGridLength(width) : DataGridLength.Auto,
                ElementStyle = (Style)Application.Current.FindResource("WrapCell"),
            });
        }

        Column(Text.Get(TextKeys.ProfilesColAccount), nameof(ProfileRow.Account), width: 160);
        Column(Text.Get(TextKeys.ProfilesColFolder), nameof(ProfileRow.Folder), width: 210);
        Column(Text.Get(TextKeys.ProfilesColSize), nameof(ProfileRow.SizeText), nameof(ProfileRow.SizeSort), 96);
        Column(Text.Get(TextKeys.ProfilesColLastUsed), nameof(ProfileRow.LastUsedText), nameof(ProfileRow.LastUsedSort), 130);
        Column(Text.Get(TextKeys.ProfilesColStatus), nameof(ProfileRow.Status), width: 150);

        grid.SelectionChanged += (_, _) => UpdateSelection();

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

    // Profiles that are selected and can be deleted: the one of the user running Vetrino and signed-in users are
    // left out here too, though the plan checks them again right before each deletion.
    private List<UserProfile> SelectedProfiles() =>
        _grid is null
            ? []
            : [.. _grid.SelectedItems.OfType<ProfileRow>().Select(r => r.Profile).Where(p => !p.IsCurrent && !p.IsSignedIn && !p.IsLeftover && !p.IsBuiltIn)];

    // The leftover entries Windows made when it replaced a profile with a temporary one: these can be repaired.
    private List<UserProfile> SelectedLeftovers() =>
        _grid is null ? [] : [.. _grid.SelectedItems.OfType<ProfileRow>().Select(r => r.Profile).Where(p => p.IsLeftover)];

    private void UpdateSelection()
    {
        var chosen = SelectedProfiles();
        DeleteButton.IsEnabled = !_busy && chosen.Count > 0;
        RepairButton.IsEnabled = !_busy && SelectedLeftovers().Count > 0;
        SelectUnusedButton.IsEnabled = !_busy && _grid is not null;
        SelectionText.Text = !_loaded || _grid is null ? string.Empty
            : chosen.Count == 0 && SelectedLeftovers().Count == 0 ? Text.Get(TextKeys.ProfilesSelectOne)
            : chosen.Count == 0 ? string.Empty
            : Text.Format(TextKeys.ProfilesSelectedCount, chosen.Count, ByteSize.Format(chosen.Sum(p => p.SizeBytes ?? 0)));
        ToolTipService.SetToolTip(DeleteButton, chosen.Count > 0 ? Text.Get(TextKeys.ProfilesDeleteWarning) : null);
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
}
