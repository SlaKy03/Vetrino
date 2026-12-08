using System.IO;
using System.Windows;
using Microsoft.Win32;
using Vetrino.Core;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Overview.Report;

namespace Vetrino.App;

/// <summary>
/// Main application window: examines the PC in the background and saves the HTML report.
/// </summary>
public partial class MainWindow : Window
{
    private PcOverview? _overview;

    public MainWindow()
    {
        InitializeComponent();
        Title = Text.Format(TextKeys.MainWindowTitle, AppInfo.Version);
    }

    private async void OnScanClick(object sender, RoutedEventArgs e)
    {
        ScanButton.IsEnabled = false;
        SaveButton.IsEnabled = false;
        ScanProgress.Visibility = Visibility.Visible;
        StatusText.Text = Text.Get(TextKeys.OverviewScanning);

        try
        {
            // The scan runs on a worker thread, so the window never freezes.
            var overview = await Task.Run(() => OverviewCollector.Collect(OverviewSources.CreateDefault()));
            _overview = overview;
            var sections = new OverviewViewBuilder().Build(overview);
            OverviewPanel.Fill(SectionsPanel, sections);

            var attention = sections.Sum(s => s.Rows.Count(r => r.Level == RowLevel.Warning));
            StatusText.Text = Text.Format(TextKeys.OverviewDone, attention);
            SaveButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            StatusText.Text = Text.Format(TextKeys.OverviewScanFailed, ex.Message);
        }
        finally
        {
            ScanProgress.Visibility = Visibility.Collapsed;
            ScanButton.IsEnabled = true;
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (_overview is null)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            FileName = ReportFiles.SuggestedName(_overview),
            Filter = Text.Get(TextKeys.OverviewReportFileFilter),
            DefaultExt = ".html",
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            ReportFiles.Save(HtmlReport.Render(_overview), dialog.FileName, overwrite: true);
            StatusText.Text = Text.Format(TextKeys.ReportFileSaved, dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            StatusText.Text = Text.Format(TextKeys.OverviewSaveFailed, ex.Message);
        }
    }
}
