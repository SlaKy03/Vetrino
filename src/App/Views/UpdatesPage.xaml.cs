using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Vetrino.Core.Background;
using Vetrino.Core.Localization;
using Vetrino.Core.Updates;

namespace Vetrino.App.Views;

/// <summary>
/// Windows Update page: asks Windows Update (through its official agent interface) which updates are waiting
/// and shows its history, with the meaning of known error codes. It only reads: nothing is downloaded,
/// installed or hidden. The search runs on a worker thread because it needs the network and can take a while; the
/// history is shown as soon as it is read, before the search ends. The window checks once when it opens (gently,
/// last of all the pages), so the page is usually filled when it is opened.
/// </summary>
public partial class UpdatesPage : UserControl
{
    private bool _busy;

    // True from the moment the window shows the page as loading until the first check starts, so a check the user
    // starts first is never repeated by the one made when the window opened.
    private bool _queued;

    public UpdatesPage()
    {
        InitializeComponent();
        Result.ShowEmpty(Text.Get(TextKeys.UpdatesEmpty));
    }

    private async void OnCheckClick(object? sender, EventArgs e) => await CheckAsync();

    /// <summary>Reads Windows Update in the background. Also used by F5.</summary>
    internal Task CheckAsync() => CheckAsync(gentle: false, CancellationToken.None);

    /// <summary>
    /// Shows the page as loading while it waits for its turn in the reads made when the window opens. The page is
    /// not busy yet: the Check button works and starts the check at once.
    /// </summary>
    internal void ShowQueued()
    {
        _queued = true;
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Get(TextKeys.UpdatesLoading));
    }

    /// <summary>
    /// The check made when the window opens, the last of several that run one after the other. It runs on a thread
    /// of its own at a low priority and stops between its parts when <paramref name="cancellation"/> is cancelled.
    /// It does nothing when the page was checked already.
    /// </summary>
    internal async Task PreloadAsync(CancellationToken cancellation)
    {
        if (_queued)
        {
            await CheckAsync(gentle: true, cancellation);
        }
    }

    private async Task CheckAsync(bool gentle, CancellationToken cancellation)
    {
        if (_busy)
        {
            return;
        }

        _queued = false;
        SetBusy(true);
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Get(TextKeys.UpdatesLoading));

        try
        {
            // Created here, on the window's thread: the report of the first look comes back to this thread.
            var firstLook = new Progress<UpdateSnapshot>(ShowFirstLook);
            var snapshot = gentle
                ? await BackgroundWork.Run(token => UpdateCollector.Collect(UpdateSources.CreateDefault(), UpdateCollector.DefaultHistory, token, firstLook), cancellation)
                : await Task.Run(() => UpdateCollector.Collect(UpdateSources.CreateDefault(), UpdateCollector.DefaultHistory, CancellationToken.None, firstLook));
            ShowSnapshot(snapshot);
        }
        catch (OperationCanceledException)
        {
            // The window is closing: nothing to show.
        }
        catch (Exception ex)
        {
            Result.ShowError(Text.Format(TextKeys.UpdatesFailed, ex.Message));
        }
        finally
        {
            SetBusy(false);
        }
    }

    // The history is local and quick: it is shown while the search, which needs the network, is still running.
    // A report that arrives after the check ended is ignored.
    private void ShowFirstLook(UpdateSnapshot snapshot)
    {
        if (_busy)
        {
            ShowSnapshot(snapshot);
        }
    }

    /// <summary>Draws what was read. Also used by the screenshots, with data made up for them.</summary>
    internal void ShowSnapshot(UpdateSnapshot snapshot)
    {
        Result.ShowSections(new UpdatesViewBuilder().Build(snapshot));
        StatusText.Text = snapshot.Searching
            ? Text.Get(TextKeys.UpdatesSearching)
            : Text.Format(TextKeys.UpdatesDone, snapshot.Pending?.Count ?? 0, snapshot.History?.Count ?? 0);
    }

    // Opens the Windows Update page of Settings; Vetrino does not wait for it and changes nothing.
    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:windowsupdate") { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            StatusText.Text = Text.Format(TextKeys.UpdatesOpenFailed, ex.Message);
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        CheckButton.IsEnabled = !busy;
    }
}
