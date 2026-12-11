using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;

namespace Vetrino.App.Views;

/// <summary>
/// Activity page: shows what Vetrino has done on this PC, read from the action log. The period reads the log again;
/// the category, "only problems" and the search only filter what was read.
/// </summary>
public partial class ActivityPage : UserControl
{
    private static readonly int[] PeriodChoices = [7, 30, 90];

    private const int DefaultDays = 30;

    private readonly Dictionary<RadioButton, ActivityCategory?> _categories = [];

    // Typing waits for a short pause before the list is filtered again, so a long log does not slow the keyboard.
    private readonly DispatcherTimer _searchDelay = new() { Interval = TimeSpan.FromMilliseconds(300) };

    private IReadOnlyList<ActionLogEntry>? _entries;
    private int _days = DefaultDays;

    public ActivityPage()
    {
        InitializeComponent();

        foreach (var days in PeriodChoices)
        {
            var choice = new RadioButton
            {
                Content = Text.Format(TextKeys.EventsDaysChoice, days),
                Tag = days,
                GroupName = "ActivityPeriod",
                IsChecked = days == DefaultDays,
                Style = Res("SegmentButton"),
            };
            choice.Checked += OnPeriodChecked;
            PeriodPanel.Children.Add(choice);
        }

        AddCategory(null, TextKeys.ActivityCategoryAll);
        AddCategory(ActivityCategory.Cleanup, TextKeys.ActivityCategoryCleanup);
        AddCategory(ActivityCategory.Repairs, TextKeys.ActivityCategoryRepairs);
        AddCategory(ActivityCategory.Startup, TextKeys.ActivityCategoryStartup);
        AddCategory(ActivityCategory.Programs, TextKeys.ActivityCategoryPrograms);

        _searchDelay.Tick += (_, _) =>
        {
            _searchDelay.Stop();
            ApplyFilter();
        };

        Result.ShowEmpty(Text.Get(TextKeys.ActivityEmpty));
    }

    private void AddCategory(ActivityCategory? category, string key)
    {
        var choice = new RadioButton
        {
            Content = Text.Get(key),
            GroupName = "ActivityCategory",
            IsChecked = category is null,
            Style = Res("SegmentButton"),
        };
        choice.Checked += OnFilterChanged;
        _categories[choice] = category;
        CategoryPanel.Children.Add(choice);
    }

    /// <summary>Selects a category, for example Cleanup when the Cleanup page opens the log.</summary>
    internal void ShowCategory(ActivityCategory? category)
    {
        foreach (var (choice, value) in _categories)
        {
            if (value == category)
            {
                choice.IsChecked = true;
            }
        }
    }

    private async void OnRefreshClick(object? sender, EventArgs e) => await RefreshAsync();

    private async void OnPeriodChecked(object sender, RoutedEventArgs e) => await RefreshAsync();

    /// <summary>Reads the action log in the background. Also used when the window opens.</summary>
    internal async Task RefreshAsync()
    {
        if (!RefreshButton.IsEnabled)
        {
            return;
        }

        var days = PeriodPanel.Children.OfType<RadioButton>()
            .Where(r => r.IsChecked == true && r.Tag is int)
            .Select(r => (int)r.Tag)
            .DefaultIfEmpty(DefaultDays)
            .First();

        RefreshButton.IsEnabled = false;
        PeriodPanel.IsEnabled = false;
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Format(TextKeys.ActivityLoading, days));

        try
        {
            // Reading the log files can take a moment, so it runs on a worker thread.
            var entries = await Task.Run(() =>
                ActionHistory.LoadEntries(SafetyServices.CreateDefault().Log, days, DateTimeOffset.Now));
            ShowEntries(entries, days);
        }
        catch (Exception ex)
        {
            _entries = null;
            Result.ShowError(Text.Format(TextKeys.ActivityFailed, ex.Message));
        }
        finally
        {
            RefreshButton.IsEnabled = true;
            PeriodPanel.IsEnabled = true;
        }
    }

    /// <summary>Shows entries read from the log. Also used by the screenshots, with made-up entries.</summary>
    internal void ShowEntries(IReadOnlyList<ActionLogEntry> entries, int days)
    {
        _entries = entries;
        _days = days;
        ApplyFilter();
    }

    private void OnFilterChanged(object sender, RoutedEventArgs e) => ApplyFilter();

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        _searchDelay.Stop();
        _searchDelay.Start();
    }

    private ActivityFilter CurrentFilter() => new(
        _categories.Where(c => c.Key.IsChecked == true).Select(c => c.Value).FirstOrDefault(),
        ProblemsBox.IsChecked == true,
        SearchInput.Text);

    private void ApplyFilter()
    {
        if (_entries is null)
        {
            return;
        }

        var total = ActivityViewBuilder.CountRuns(_entries);
        if (total == 0)
        {
            StatusText.Text = string.Empty;
            Result.ShowEmpty(Text.Format(TextKeys.ActivityNone, _days));
            return;
        }

        var filter = CurrentFilter();
        var sections = new ActivityViewBuilder().Build(_entries, filter);
        if (sections.Count == 0)
        {
            StatusText.Text = string.Empty;
            Result.ShowEmpty(Text.Format(TextKeys.ActivityNoneFiltered, _days));
            return;
        }

        Result.ShowSections(sections);
        StatusText.Text = filter.IsEmpty
            ? Text.Format(TextKeys.ActivityDone, sections.Count, _days)
            : Text.Format(TextKeys.ActivityDoneFiltered, sections.Count, total, _days);
    }

    private static Style Res(string key) => (Style)Application.Current.FindResource(key);
}
