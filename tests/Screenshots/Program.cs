using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vetrino.App;
using Vetrino.App.Views;
using Vetrino.App.Theming;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Settings;

namespace Vetrino.Screenshots;

/// <summary>
/// Opens the real main window, fills the pages with sample data and saves one PNG per
/// page and theme. Usage: Vetrino.Screenshots &lt;output folder&gt;
/// </summary>
internal static class Program
{
    private const int Scale = 2;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Usage: Vetrino.Screenshots <output folder>");
            return 2;
        }

        var outputFolder = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(outputFolder);

        MainWindow.LoadOnOpen = false;
        var app = new Vetrino.App.App();
        app.InitializeComponent();
        ThemeManager.Initialize();

        var window = new MainWindow
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = 0,
            Top = 0,
            ShowActivated = false,
        };
        window.Show();

        FillOverview(window);
        FillEvents(window);
        FillRepairs(window);
        FillCleanup(window);
        window.StartupView.ShowList(SampleData.Startup());
        window.ProgramsView.ShowList(SampleData.Programs());
        window.PrintersView.ShowScan(SampleData.Printers());
        window.ProfilesView.ShowList(SampleData.Profiles());
        FillActivity(window);
        window.UpdatesView.ShowSnapshot(SampleData.Updates());

        foreach (var (theme, themeName) in new[] { (ThemeChoice.Light, "light"), (ThemeChoice.Dark, "dark") })
        {
            ThemeManager.SetMode(theme);

            window.OverviewNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"overview-{themeName}.png"));

            // The Network card, with the virtual adapters folded and then opened.
            var networkTitle = NetworkTitle(window);
            ScrollToCard(window, networkTitle, atEnd: false);
            Save(window, Path.Combine(outputFolder, $"overview-network-{themeName}.png"));
            if ((networkTitle.Parent as Panel)?.Children.OfType<Expander>().FirstOrDefault() is { } folded)
            {
                folded.IsExpanded = true;
                ScrollToCard(window, networkTitle, atEnd: true);
                Save(window, Path.Combine(outputFolder, $"overview-network-virtual-{themeName}.png"));
                folded.IsExpanded = false;
            }

            window.OverviewView.Result.ResultsState.ScrollToHome();

            // The three tabs of the event log: the problems (the first line is selected, as when the page opens),
            // the steps for all of them (the top, then the end), and the description of two different lines.
            window.EventsNav.IsChecked = true;
            window.EventsView.Tabs.SelectedIndex = 0;
            Save(window, Path.Combine(outputFolder, $"events-{themeName}.png"));

            window.EventsView.Tabs.SelectedIndex = 1;
            Save(window, Path.Combine(outputFolder, $"events-solutions-{themeName}.png"));
            window.EventsView.SolutionsScroll.ScrollToEnd();
            Save(window, Path.Combine(outputFolder, $"events-solutions-end-{themeName}.png"));
            window.EventsView.SolutionsScroll.ScrollToHome();

            window.EventsView.Tabs.SelectedIndex = 2;
            Save(window, Path.Combine(outputFolder, $"events-details-{themeName}.png"));
            window.EventsView.SelectLine(2);
            Save(window, Path.Combine(outputFolder, $"events-details-disk-{themeName}.png"));
            window.EventsView.SelectLine(0);

            window.RepairsNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"repairs-{themeName}.png"));

            window.CleanupNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"cleanup-{themeName}.png"));

            // The same page scrolled down, to show the summary of a finished cleanup.
            window.CleanupView.PageScroll.ScrollToEnd();
            Save(window, Path.Combine(outputFolder, $"cleanup-result-{themeName}.png"));
            window.CleanupView.PageScroll.ScrollToHome();

            window.StartupNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"startup-{themeName}.png"));

            window.ProgramsNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"programs-{themeName}.png"));

            window.ProfilesNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"profiles-{themeName}.png"));

            // These two pages are read when the window opens: until then (or while it reads) they show "loading".
            window.ProfilesView.ShowQueued();
            Save(window, Path.Combine(outputFolder, $"profiles-loading-{themeName}.png"));

            // The list as soon as it is read, while the folders are still being measured.
            var listed = SampleData.Profiles();
            window.ProfilesView.ShowMeasuring(listed with { Profiles = [.. listed.Profiles.Select(p => p with { SizeBytes = null })] });
            Save(window, Path.Combine(outputFolder, $"profiles-measuring-{themeName}.png"));
            window.ProfilesView.ShowList(SampleData.Profiles());

            window.UpdatesNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"updates-{themeName}.png"));

            window.UpdatesView.ShowQueued();
            Save(window, Path.Combine(outputFolder, $"updates-loading-{themeName}.png"));

            // The history comes first; the search (network) is still running.
            window.UpdatesView.ShowSnapshot(SampleData.Updates() with { Pending = null, PendingProblem = null, Searching = true });
            Save(window, Path.Combine(outputFolder, $"updates-searching-{themeName}.png"));
            window.UpdatesView.ShowSnapshot(SampleData.Updates());

            window.PrintersNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"printers-{themeName}.png"));

            window.ActivityNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"activity-{themeName}.png"));

            window.SetMenuCollapsed(true);
            window.OverviewNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"menu-collapsed-{themeName}.png"));
            window.SetMenuCollapsed(false);

            // The title bar with Simulation on, to check the state is easy to see.
            window.SimulationSwitch.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"title-bar-simulation-{themeName}.png"));
            window.SimulationSwitch.IsChecked = false;

            // The status bar when an administrator account runs Vetrino for the person signed in.
            window.ShowOtherUser(new Vetrino.Core.Settings.SessionUsers(@"CONTOSO\helpdesk-admin", @"CONTOSO\anna"));
            Save(window, Path.Combine(outputFolder, $"status-other-user-{themeName}.png"));
            window.ShowOtherUser(new Vetrino.Core.Settings.SessionUsers("anna", "anna"));
        }

        IconSheet.Save(Path.Combine(outputFolder, "icon-sheet.png"));

        window.Close();
        app.Shutdown();
        return 0;
    }

    private static void FillOverview(MainWindow window)
    {
        for (var i = 0; i < 30; i++)
        {
            window.OverviewView.SampleLive();
        }

        window.OverviewView.ShowOverview(SampleData.Overview());
        window.OverviewView.SaveButton.IsEnabled = true;
    }

    // The title of the Network card of the overview: the text in the card style, not the one of the dashboard tile.
    private static TextBlock NetworkTitle(MainWindow window)
    {
        window.UpdateLayout();
        var cardTitle = Application.Current.FindResource("CardTitle");
        return Descendants(window.OverviewView)
            .OfType<TextBlock>()
            .First(t => ReferenceEquals(t.Style, cardTitle) && t.Text == Text.Get(TextKeys.OverviewNetwork));
    }

    // Scrolls the overview to the card the title belongs to: its top at the top of the page, or its end at the bottom.
    private static void ScrollToCard(MainWindow window, TextBlock title, bool atEnd)
    {
        var scroll = window.OverviewView.Result.ResultsState;
        window.UpdateLayout();

        var card = (FrameworkElement)((FrameworkElement)title.Parent).Parent;
        var top = card.TransformToAncestor((Visual)scroll.Content).Transform(new Point(0, 0)).Y;
        var offset = atEnd ? top + card.ActualHeight - scroll.ViewportHeight + 12 : top - 8;
        scroll.ScrollToVerticalOffset(Math.Max(0, offset));
        window.UpdateLayout();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var inner in Descendants(child))
            {
                yield return inner;
            }
        }
    }

    private static void FillEvents(MainWindow window)
    {
        var diagnosis = SampleData.Events();
        window.EventsView.ShowDiagnosis(diagnosis);
        var problems = diagnosis.Findings.Count + diagnosis.Problems.Count + diagnosis.Recurring.Count;
        window.EventsView.StatusText.Text = Text.Format(TextKeys.EventsDone, problems);
    }

    private static void FillRepairs(MainWindow window)
    {
        var page = window.RepairsView;
        SectionCards.Fill(page.ResultPanel, new RepairsViewBuilder().Build(SampleData.Repairs()));
        page.ShowOutput([.. SampleData.RepairOutput]);
        page.OutputExpander.IsExpanded = true;
        page.StatusText.Text = Text.Format(TextKeys.RepairsDone, RepairCatalog.Get(RepairId.Network).Title, 3, 0, 0);
    }

    private static void FillCleanup(MainWindow window)
    {
        var page = window.CleanupView;
        page.ShowBackups(SampleData.Backups());
        page.ShowScan(SampleData.Cleanup());
        page.ShowResult(SampleData.CleanupRun(), SampleData.CleanupRemoved);
    }

    private static void FillActivity(MainWindow window)
    {
        // A run with many files and long paths, the case that used to be hard to read, among a few short ones.
        window.ActivityView.ShowEntries(SampleData.Activity(), 30);
    }

    private static void Save(MainWindow window, string path)
    {
        // Let the window apply the new palette and finish its layout before drawing it.
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        window.UpdateLayout();

        var root = (FrameworkElement)window.Content;
        var width = (int)Math.Ceiling(root.ActualWidth);
        var height = (int)Math.Ceiling(root.ActualHeight);
        var bitmap = new RenderTargetBitmap(width * Scale, height * Scale, 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bitmap.Render(root);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
        Console.WriteLine($"Saved {path} ({width}x{height})");
    }
}
