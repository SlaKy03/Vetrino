using System.Windows;
using System.Windows.Controls;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;

namespace Vetrino.App.Views;

/// <summary>Activity page: shows what Vetrino has done on this PC, read from the action log.</summary>
public partial class ActivityPage : UserControl
{
    private static readonly int[] PeriodChoices = [7, 30, 90];

    private const int DefaultDays = 30;

    public ActivityPage()
    {
        InitializeComponent();

        foreach (var days in PeriodChoices)
        {
            PeriodPanel.Children.Add(new RadioButton
            {
                Content = Text.Format(TextKeys.EventsDaysChoice, days),
                Tag = days,
                GroupName = "ActivityPeriod",
                IsChecked = days == DefaultDays,
                Style = (Style)Application.Current.FindResource("SegmentButton"),
            });
        }

        Result.ShowEmpty(Text.Get(TextKeys.ActivityEmpty));
    }

    private async void OnRefreshClick(object? sender, EventArgs e) => await RefreshAsync();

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
            var sections = await Task.Run(() =>
            {
                var log = SafetyServices.CreateDefault().Log;
                return new ActivityViewBuilder().Build(ActionHistory.LoadEntries(log, days, DateTimeOffset.Now));
            });

            if (sections.Count == 0)
            {
                Result.ShowEmpty(Text.Format(TextKeys.ActivityNone, days));
            }
            else
            {
                Result.ShowSections(sections);
                StatusText.Text = Text.Format(TextKeys.ActivityDone, sections.Count, days);
            }
        }
        catch (Exception ex)
        {
            Result.ShowError(Text.Format(TextKeys.ActivityFailed, ex.Message));
        }
        finally
        {
            RefreshButton.IsEnabled = true;
            PeriodPanel.IsEnabled = true;
        }
    }
}
