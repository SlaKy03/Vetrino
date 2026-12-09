using System.Windows;
using Vetrino.Core;
using Vetrino.Core.Localization;

namespace Vetrino.App;

/// <summary>
/// Main application window: a sidebar to switch between pages that share one session.
/// </summary>
public partial class MainWindow : Window
{
    private readonly SessionState _session = new();

    public MainWindow()
    {
        InitializeComponent();
        Title = Text.Format(TextKeys.MainWindowTitle, AppInfo.Version);
        VersionText.Text = AppInfo.Version;
        OverviewView.Attach(_session);
        EventsView.Attach(_session);
    }

    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        // Checked also fires while the window is being built, before every page exists.
        if (OverviewView is null || EventsView is null)
        {
            return;
        }

        OverviewView.Visibility = OverviewNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        EventsView.Visibility = EventsNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }
}
