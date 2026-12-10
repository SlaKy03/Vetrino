using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vetrino.App;
using Vetrino.App.Views;
using Vetrino.App.Theming;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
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
        window.StartupView.ShowList(SampleData.Startup());

        foreach (var (theme, themeName) in new[] { (ThemeChoice.Light, "light"), (ThemeChoice.Dark, "dark") })
        {
            ThemeManager.SetMode(theme);

            window.OverviewNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"overview-{themeName}.png"));

            window.EventsNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"events-{themeName}.png"));

            window.RepairsNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"repairs-{themeName}.png"));

            window.StartupNav.IsChecked = true;
            Save(window, Path.Combine(outputFolder, $"startup-{themeName}.png"));
        }

        window.Close();
        app.Shutdown();
        return 0;
    }

    private static void FillOverview(MainWindow window)
    {
        var sections = new OverviewViewBuilder().Build(SampleData.Overview());
        window.OverviewView.Result.ShowSections(sections);
        var attention = sections.Sum(s => s.Rows.Count(r => r.Level == RowLevel.Warning));
        window.OverviewView.StatusText.Text = Text.Format(TextKeys.OverviewDone, attention);
        window.OverviewView.SaveButton.IsEnabled = true;
    }

    private static void FillEvents(MainWindow window)
    {
        var diagnosis = SampleData.Events();
        window.EventsView.Result.ShowSections(new Vetrino.Core.Events.EventsViewBuilder().Build(diagnosis));
        var problems = diagnosis.Findings.Count + diagnosis.Problems.Count + diagnosis.Recurring.Count;
        window.EventsView.StatusText.Text = Text.Format(TextKeys.EventsDone, problems);
    }

    private static void FillRepairs(MainWindow window)
    {
        var page = window.RepairsView;
        SectionCards.Fill(page.ResultPanel, new RepairsViewBuilder().Build(SampleData.Repairs()));
        page.OutputCard.Visibility = Visibility.Visible;
        page.OutputBox.Text = string.Join(Environment.NewLine, SampleData.RepairOutput);
        page.StatusText.Text = Text.Format(TextKeys.RepairsDone, RepairCatalog.Get(RepairId.Network).Title, 3, 0, 0);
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
