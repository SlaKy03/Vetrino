using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Vetrino.App.Theming;
using Vetrino.Core;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;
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

    // Cancelled when the window is closed, so the reads made at start stop instead of going on.
    private readonly CancellationTokenSource _closing = new();

    public MainWindow()
    {
        // Read before the window is built: building it already checks the first page.
        var launch = Elevation.Current;
        InitializeComponent();
        Title = Text.Format(TextKeys.MainWindowTitle, AppInfo.Version);
        ShowVersion();
        ShowOtherUser(SessionUsers.FromSystem());
        OverviewView.Attach(_session);
        OverviewView.QuickActionRequested += OnQuickActionRequested;
        EventsView.Attach(_session);
        EventsView.RepairsRequested += OnRepairsRequested;
        RepairsView.Attach(_session);
        CleanupView.Attach(_session);
        CleanupView.ActivityRequested += OnCleanupActivityRequested;
        StartupView.Attach(_session);
        ProfilesView.Attach(_session);
        ActivityView.Attach(_session);
        ProgramsView.Attach(_session);
        PrintersView.Attach(_session);

        // Show the saved choice; the Checked events only react while the window is ready.
        (ThemeManager.Mode switch
        {
            ThemeChoice.Light => ThemeLight,
            ThemeChoice.Dark => ThemeDark,
            _ => ThemeSystem,
        }).IsChecked = true;

        ApplyLaunchOptions(launch);
        Closed += (_, _) => _closing.Cancel();
    }

    private bool _launchApplied;

    // Said once in the status bar, with the details in the tooltip: per-user parts are those of the account Vetrino runs as.
    internal void ShowOtherUser(SessionUsers users)
    {
        if (!users.IsOtherUser)
        {
            OtherUserText.Visibility = Visibility.Collapsed;
            return;
        }

        OtherUserText.Text = Text.Format(TextKeys.StatusOtherUser, users.ProcessUser, users.SessionUser!);
        var tip = Text.Format(TextKeys.StatusOtherUserTip, users.ProcessUser, users.SessionUser!);
        OtherUserText.ToolTip = tip;
        AutomationProperties.SetHelpText(OtherUserText, tip);
        OtherUserText.Visibility = Visibility.Visible;
    }

    // After "Restart as administrator" the new window opens as the old one was: same switch, same page.
    private void ApplyLaunchOptions(LaunchOptions options)
    {
        if (options.Page is { } page && FindName(NavName(page)) is RadioButton nav)
        {
            nav.IsChecked = true;
        }

        SimulationSwitch.IsChecked = options.Simulation;
        _launchApplied = true;
        RememberForRestart();
    }

    private static string NavName(string page) => string.Concat(char.ToUpperInvariant(page[0]).ToString(), page.AsSpan(1), "Nav");

    private void RememberForRestart()
    {
        if (!_launchApplied)
        {
            return;
        }

        var page = LaunchOptions.Pages.FirstOrDefault(p => FindName(NavName(p)) is RadioButton { IsChecked: true });
        Elevation.Current = new LaunchOptions(SimulationSwitch.IsChecked == true, page);
    }

    private void OnSourceInitialized(object? sender, EventArgs e) => ThemeManager.StyleTitleBar(this);

    // The number is always shown; a label such as "dev" is shown only when the build is not a final release.
    private void ShowVersion()
    {
        var (number, preRelease) = AppInfo.SplitVersion(AppInfo.Version);
        VersionText.Text = string.Concat("v", number);
        System.Windows.Automation.AutomationProperties.SetName(VersionText, Text.Format(TextKeys.WindowVersion, number));

        if (preRelease is not null)
        {
            PreReleaseText.Text = preRelease;
            System.Windows.Automation.AutomationProperties.SetName(PreReleaseText, Text.Get(TextKeys.WindowPreRelease));
            PreReleaseChip.Visibility = Visibility.Visible;
        }
    }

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

        var maximizeName = Text.Get(maximized ? TextKeys.WindowRestore : TextKeys.WindowMaximize);
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = maximizeName;
        System.Windows.Automation.AutomationProperties.SetName(MaximizeButton, maximizeName);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!LoadOnOpen)
        {
            return;
        }

        // The two slowest pages show "loading" from the start, so a page opened before its turn is not blank.
        ProfilesView.ShowQueued();
        UpdatesView.ShowQueued();

        // One after the other: the overview first, because it is the page that opens, and the slow event logs last.
        // Each page reports its own failure, so a failed read never stops the next one.
        await OverviewView.RefreshAsync();
        await StartupView.ReadAsync();
        await ProgramsView.ReadAsync();
        await PrintersView.ReadAsync();
        await ActivityView.RefreshAsync();
        await EventsView.RefreshAsync();

        // Then the two that cost the most: the profile folders are measured (disk) and Windows Update is asked
        // (network, can take a minute). Both run gently, one at a time, and a page the user already read is skipped.
        await ProfilesView.PreloadAsync(_closing.Token);
        await UpdatesView.PreloadAsync(_closing.Token);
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

    private bool _menuCollapsed;
    private readonly Dictionary<RadioButton, object?> _navNames = [];

    private void OnMenuClick(object sender, RoutedEventArgs e) => SetMenuCollapsed(!_menuCollapsed);

    // The collapsed menu is a column of centred icons (names move to tooltips); group titles keep a small
    // gap so the groups stay apart; theme choice and tagline are hidden.
    internal void SetMenuCollapsed(bool collapsed)
    {
        if (_menuCollapsed == collapsed)
        {
            return;
        }

        _menuCollapsed = collapsed;
        SideColumn.Width = new GridLength(collapsed ? 64 : 220);

        // The menu button stays over the sidebar icons; the name and the version next to it do not move.
        MenuButton.Margin = new Thickness(collapsed ? 17 : 23, 0, 0, 0);
        var visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        SidebarPanel.Margin = new Thickness(collapsed ? 8 : 16);
        TaglineText.Visibility = visibility;
        ThemePanel.Visibility = visibility;
        foreach (var group in NavPanel.Children.OfType<TextBlock>())
        {
            group.Opacity = collapsed ? 0 : 1;
            group.Height = collapsed ? 10 : double.NaN;
        }

        foreach (var nav in NavPanel.Children.OfType<RadioButton>())
        {
            nav.Padding = collapsed ? new Thickness(2, 9, 3, 9) : new Thickness(0, 9, 10, 9);

            // The page name moves to the tooltip while the menu shows only the icons.
            if (collapsed)
            {
                _navNames[nav] = nav.Content;
                nav.ToolTip = nav.Content;
                System.Windows.Automation.AutomationProperties.SetName(nav, nav.Content?.ToString());
                nav.Content = string.Empty;
            }
            else
            {
                nav.Content = _navNames.GetValueOrDefault(nav, nav.Content);
                nav.ToolTip = null;
                nav.ClearValue(System.Windows.Automation.AutomationProperties.NameProperty);
            }
        }
    }

    private void OnSimulationChanged(object sender, RoutedEventArgs e)
    {
        _session.Simulation = SimulationSwitch.IsChecked == true;
        StatusBarText.Text = Text.Get(_session.Simulation ? TextKeys.StatusSimulating : TextKeys.StatusReady);
        RememberForRestart();
    }

    // Ctrl+1..7 open the pages in menu order, Ctrl+8 Windows Update, Ctrl+9 Printers, F5 reads the open page again.
    private async void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        RadioButton? target = null;
        if (ctrl)
        {
            target = e.Key switch
            {
                Key.D1 => OverviewNav,
                Key.D2 => EventsNav,
                Key.D3 => RepairsNav,
                Key.D4 => CleanupNav,
                Key.D5 => StartupNav,
                Key.D6 => ProgramsNav,
                Key.D7 => ActivityNav,
                Key.D8 => UpdatesNav,
                Key.D9 => PrintersNav,
                _ => null,
            };
        }

        if (target is not null)
        {
            target.IsChecked = true;
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F5 && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            if (OverviewNav.IsChecked == true) { await OverviewView.RefreshAsync(); }
            else if (EventsNav.IsChecked == true) { await EventsView.RefreshAsync(); }
            else if (CleanupNav.IsChecked == true) { await CleanupView.AnalyzeAsync(); }
            else if (StartupNav.IsChecked == true) { await StartupView.ReadAsync(); }
            else if (ProgramsNav.IsChecked == true) { await ProgramsView.ReadAsync(); }
            else if (PrintersNav.IsChecked == true) { await PrintersView.ReadAsync(); }
            else if (ProfilesNav.IsChecked == true) { await ProfilesView.ReadAsync(); }
            else if (ActivityNav.IsChecked == true) { await ActivityView.RefreshAsync(); }
            else if (UpdatesNav.IsChecked == true) { await UpdatesView.CheckAsync(); }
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

    private async void OnRepairsRequested(object? sender, IReadOnlyList<RepairId> ids)
    {
        // The Repairs page shows each confirmation and the progress; the steps run in the order of the list.
        RepairsNav.IsChecked = true;
        await RepairsView.StartSequenceAsync(ids, _session.Simulation ? ExecutionMode.Simulate : ExecutionMode.Apply);
    }

    private async void OnQuickActionRequested(object? sender, RepairId id)
    {
        // Temporary files are cleaned from the Cleanup page: it shows the space first and offers the other places too.
        if (id == RepairId.TempFiles)
        {
            CleanupNav.IsChecked = true;
            await CleanupView.AnalyzeAsync();
            return;
        }

        // Show the Repairs page first, so the confirmation and the progress appear where the user expects them.
        RepairsNav.IsChecked = true;
        await RepairsView.StartAsync(RepairCatalog.Get(id), _session.Simulation ? ExecutionMode.Simulate : ExecutionMode.Apply);
    }

    // The Cleanup page shows a summary only; its files, backups and errors are in the activity log.
    private async void OnCleanupActivityRequested(object? sender, EventArgs e)
    {
        ActivityNav.IsChecked = true;
        ActivityView.ShowCategory(ActivityCategory.Cleanup);
        await ActivityView.RefreshAsync();
    }

    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        // Checked also fires while the window is being built, before every page exists.
        if (OverviewView is null || EventsView is null || RepairsView is null || CleanupView is null || StartupView is null || ProgramsView is null || ProfilesView is null || UpdatesView is null || ActivityView is null || PrintersView is null)
        {
            return;
        }

        OverviewView.Visibility = OverviewNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        EventsView.Visibility = EventsNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        RepairsView.Visibility = RepairsNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        CleanupView.Visibility = CleanupNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        StartupView.Visibility = StartupNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ProgramsView.Visibility = ProgramsNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PrintersView.Visibility = PrintersNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ProfilesView.Visibility = ProfilesNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ActivityView.Visibility = ActivityNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        UpdatesView.Visibility = UpdatesNav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        RememberForRestart();
    }
}
