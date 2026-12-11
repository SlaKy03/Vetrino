using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Vetrino.Core.Localization;
using Vetrino.Core.Updates;

namespace Vetrino.App.Views;

/// <summary>
/// Windows Update page: asks Windows Update (through its official agent interface) which updates are waiting
/// and shows its history, with the meaning of known error codes. It only reads: nothing is downloaded,
/// installed or hidden. The search runs on a worker thread because it needs the network and can take a while.
/// </summary>
public partial class UpdatesPage : UserControl
{
    private bool _busy;

    public UpdatesPage()
    {
        InitializeComponent();
        Result.ShowEmpty(Text.Get(TextKeys.UpdatesEmpty));
    }

    private async void OnCheckClick(object? sender, EventArgs e) => await CheckAsync();

    /// <summary>Reads Windows Update in the background. Also used by F5.</summary>
    internal async Task CheckAsync()
    {
        if (_busy)
        {
            return;
        }

        SetBusy(true);
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Get(TextKeys.UpdatesLoading));

        try
        {
            var snapshot = await Task.Run(() => UpdateCollector.Collect(UpdateSources.CreateDefault()));
            ShowSnapshot(snapshot);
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

    /// <summary>Draws what was read. Also used by the screenshots, with data made up for them.</summary>
    internal void ShowSnapshot(UpdateSnapshot snapshot)
    {
        Result.ShowSections(new UpdatesViewBuilder().Build(snapshot));
        StatusText.Text = Text.Format(TextKeys.UpdatesDone, snapshot.Pending?.Count ?? 0, snapshot.History?.Count ?? 0);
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
