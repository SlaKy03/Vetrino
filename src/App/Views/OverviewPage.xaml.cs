using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Overview.Report;

namespace Vetrino.App.Views;

/// <summary>PC overview page: examines the PC in the background and saves the HTML report.</summary>
public partial class OverviewPage : UserControl
{
    private SessionState _session = new();

    public OverviewPage()
    {
        InitializeComponent();
        Result.ShowEmpty(Text.Get(TextKeys.OverviewEmpty));
    }

    internal void Attach(SessionState session) => _session = session;

    private async void OnScanClick(object? sender, EventArgs e)
    {
        ScanButton.IsEnabled = false;
        SaveButton.IsEnabled = false;
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Get(TextKeys.OverviewScanning));

        try
        {
            // The scan runs on a worker thread, so the window never freezes.
            var overview = await Task.Run(() => OverviewCollector.Collect(OverviewSources.CreateDefault()));
            _session.Overview = overview;
            var sections = new OverviewViewBuilder().Build(overview);
            Result.ShowSections(sections);

            var attention = sections.Sum(s => s.Rows.Count(r => r.Level == RowLevel.Warning));
            StatusText.Text = Text.Format(TextKeys.OverviewDone, attention);
            SaveButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            StatusText.Text = string.Empty;
            Result.ShowError(Text.Format(TextKeys.OverviewScanFailed, ex.Message));
        }
        finally
        {
            ScanButton.IsEnabled = true;
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var overview = _session.Overview;
        if (overview is null)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            FileName = ReportFiles.SuggestedName(overview),
            Filter = Text.Get(TextKeys.OverviewReportFileFilter),
            DefaultExt = ".html",
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        try
        {
            // The report also holds the event log diagnosis and the repairs of this session when there are any.
            ReportFiles.Save(HtmlReport.Render(overview, null, _session.Events, _session.Runs), dialog.FileName, overwrite: true);
            StatusText.Text = Text.Format(TextKeys.ReportFileSaved, dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            StatusText.Text = Text.Format(TextKeys.OverviewSaveFailed, ex.Message);
        }
    }
}
