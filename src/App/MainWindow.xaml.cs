using System.ComponentModel;
using System.Windows;
using Vetrino.App.Theming;
using Vetrino.Core;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Settings;

namespace Vetrino.App;

/// <summary>
/// Main application window: a sidebar to switch between pages that share one session.
/// </summary>
public partial class MainWindow : Window
{
    private readonly SessionState _session = new();

    /// <summary>
    /// Reads the PC when the window opens, so every page already shows data. The screenshot tool turns it off,
    /// because it fills the pages with made-up data.
    /// </summary>
    internal static bool LoadOnOpen { get; set; } = true;

    public MainWindow()
    {
        InitializeComponent();
        Title = Text.Format(TextKeys.MainWindowTitle, AppInfo.Version);
        VersionText.Text = AppInfo.Version;
        OverviewView.Attach(_session);
        OverviewView.QuickActionRequested += OnQuickActionRequested;
        EventsView.Attach(_session);
        RepairsView.Attach(_session);
        StartupView.Attach(_session);
        ProgramsView.Attach(_session);

        // Show the saved choice; the Checked events only react while the window is ready.
        (ThemeManager.Mode switch
        {
            ThemeChoice.Light => ThemeLight,
            ThemeChoice.Dark => ThemeDark,
            _ => ThemeSystem,
        }).IsChecked = true;
    }

    private void OnSourceInitialized(object? sender, EventArgs e) => ThemeManager.StyleTitleBar(this);

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void OnMaximizeClick(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            SystemCommands.RestoreWindow(this);
        }
        else
        {
            SystemCommands.MaximizeWindow(this);
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

    private void OnStateChanged(object? sender, EventArgs e)
    {
        var maximized = WindowState == WindowState.Maximized;

        // A maximized window without a system frame is a few pixels larger than the screen on every side.
        RootGrid.Margin = maximized ? new Thickness(SystemParameters.WindowNonClientFrameThickness.Left) : new Thickness(0);

        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        System.Windows.Automation.AutomationProperties.SetName(
            MaximizeButton, Text.Get(maximized ? TextKeys.WindowRestore : TextKeys.WindowMaximize));
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!LoadOnOpen)
        {
            return;
        }

        // One after the other: the overview first, because it is the page that opens, and the slow event logs last.
        // Each page reports its own failure, so a failed read never stops the next one.
        await OverviewView.RefreshAsync();
        await StartupView.ReadAsync();
        await ProgramsView.ReadAsync();
        await ActivityView.RefreshAsync();
        await EventsView.RefreshAsync();
    }

    // A change that is running is never cut off by closing the window: the Windows tool it started
    // (DISM, for example) would keep going and the log would miss its outcome.
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (RunningChange.IsActive)
        {
            e.Cancel = true;
            MessageBox.Show(this, Text.Get(TextKeys.RepairsBusyClosing), Title, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnThemeChecked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded && !IsInitialized)
        {
            return;
        }

        var mode = ReferenceEquals(sender, ThemeLight) ? ThemeChoice.Light
            : ReferenceEquals(sender, ThemeDark) ? ThemeChoice.Dark
            : ThemeChoice.System;
        if (mode != ThemeManager.Mode)
        {
            ThemeManager.SetMode(mode);
        }
    }

    private async void OnQuickActionRequested(object? sender, RepairId id)
    {
        // Show the Repairs page first, so the confirmation and the progress appear where the user expects them.
        RepairsNav.IsChecked = true;
        await RepairsView.StartAsync(RepairCatalog.Get(id), ExecutionMode.Apply);
    }

    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        // Checked also fires while the window is being built, before every page exists.
        if (OverviewView is null || EventsView is null || RepairsView is null || StartupView is null || ProgramsView is null || ActivityView is null)
        {
            return;
        }

        OverviewView.Visibility = OverviewNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        EventsView.Visibility = EventsNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        RepairsView.Visibility = RepairsNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        StartupView.Visibility = StartupNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ProgramsView.Visibility = ProgramsNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ActivityView.Visibility = ActivityNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }
}
