using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Overview.Report;
using Vetrino.Core.Repairs;

namespace Vetrino.App.Views;

/// <summary>PC overview page: examines the PC in the background and saves the HTML report.</summary>
public partial class OverviewPage : UserControl
{
    private readonly LiveCards _live = new();
    private SessionState _session = new();

    public OverviewPage()
    {
        InitializeComponent();
        Loaded += (_, _) => _live.Start();
        Unloaded += (_, _) => _live.Stop();
        Result.ShowEmpty(Text.Get(TextKeys.OverviewEmpty));

        var tiles = new TilePanel { MinTileWidth = 170, Gap = 8 };
        QuickActionsHost.Children.Add(tiles);
        foreach (var id in QuickActions.All)
        {
            // The temporary files tile opens the Cleanup page, which measures first and can do more.
            var info = RepairCatalog.Get(id);
            var title = id == RepairId.TempFiles ? Text.Get(TextKeys.CleanupQuickTitle) : info.Title;
            var button = new Button
            {
                Content = TileContent(id, title),
                ToolTip = id == RepairId.TempFiles ? Text.Get(TextKeys.CleanupIntro) : info.Description,
                Style = (Style)Application.Current.FindResource("ActionTile"),
                Tag = id,
            };
            AutomationProperties.SetName(button, title);
            button.Click += (_, _) => QuickActionRequested?.Invoke(this, id);
            tiles.Children.Add(button);
        }
    }

    // A small icon above the title, so the four actions can be told apart at a glance.
    private static StackPanel TileContent(RepairId id, string title)
    {
        var icon = new TextBlock
        {
            Text = RepairIcons.Glyph(id),
            FontFamily = new FontFamily(RepairIcons.FontFamily),
            FontSize = 18,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 4),
        };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

        var panel = new StackPanel();
        panel.Children.Add(icon);
        panel.Children.Add(new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center });
        return panel;
    }

    /// <summary>
    /// Raised when the user picks a quick action; the window opens the repair with its confirmation, or the Cleanup
    /// page for the temporary files.
    /// </summary>
    internal event EventHandler<RepairId>? QuickActionRequested;

    internal void Attach(SessionState session) => _session = session;

    private async void OnScanClick(object? sender, EventArgs e) => await RefreshAsync();

    /// <summary>Examines the PC in the background and shows the dashboard. Also used when the window opens.</summary>
    internal async Task RefreshAsync()
    {
        if (!ScanButton.IsEnabled)
        {
            return;
        }

        ScanButton.IsEnabled = false;
        SaveButton.IsEnabled = false;
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Get(TextKeys.OverviewScanning));

        try
        {
            // The scan runs on a worker thread, so the window never freezes.
            var overview = await Task.Run(() => OverviewCollector.Collect(OverviewSources.CreateDefault()));
            _session.Overview = overview;
            ShowOverview(overview);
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

    /// <summary>Draws the dashboard and the detailed list. Also used by the screenshots, with a PC made up for them.</summary>
    internal void ShowOverview(PcOverview overview)
    {
        var sections = new OverviewViewBuilder().Build(overview);
        var details = new StackPanel();
        // The summary chips go on top of the dashboard, so what needs attention is the first thing seen.
        SectionCards.Fill(details, sections, summary: false);

        var heading = new TextBlock
        {
            Text = Text.Get(TextKeys.DashboardDetails),
            Style = (Style)Application.Current.FindResource("CardTitle"),
            Margin = new Thickness(0, 4, 0, 10),
        };

        Result.ShowElements([SectionCards.BuildSummary(sections), DashboardCards.BuildTiles(new DashboardBuilder().Build(overview)), _live.Root, heading, details]);

        var attention = sections.Sum(s => s.Rows.Count(r => r.Level == RowLevel.Warning));
        StatusText.Text = Text.Format(TextKeys.OverviewDone, attention);
    }

    /// <summary>Takes one reading for the live charts. Used by the screenshots.</summary>
    internal void SampleLive() => _live.Sample();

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
