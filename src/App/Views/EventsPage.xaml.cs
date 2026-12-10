using System.Windows;
using System.Windows.Controls;
using Vetrino.Core.Events;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;

namespace Vetrino.App.Views;

/// <summary>Event log page: reads the Windows logs in the background and explains what they show.</summary>
public partial class EventsPage : UserControl
{
    private static readonly int[] PeriodChoices = [7, 30, 90];

    private SessionState _session = new();

    public EventsPage()
    {
        InitializeComponent();

        foreach (var days in PeriodChoices)
        {
            PeriodPanel.Children.Add(new RadioButton
            {
                Content = Text.Format(TextKeys.EventsDaysChoice, days),
                Tag = days,
                GroupName = "Period",
                IsChecked = days == EventAnalyzer.DefaultDays,
                Style = (Style)Application.Current.FindResource("SegmentButton"),
            });
        }

        Result.ShowEmpty(Text.Get(TextKeys.EventsEmpty));
    }

    internal void Attach(SessionState session) => _session = session;

    private async void OnScanClick(object? sender, EventArgs e) => await RefreshAsync();

    /// <summary>Reads the logs in the background. Also used when the window opens.</summary>
    internal async Task RefreshAsync()
    {
        if (!ScanButton.IsEnabled)
        {
            return;
        }

        var days = PeriodPanel.Children.OfType<RadioButton>()
            .Where(r => r.IsChecked == true && r.Tag is int)
            .Select(r => (int)r.Tag)
            .DefaultIfEmpty(EventAnalyzer.DefaultDays)
            .First();

        ScanButton.IsEnabled = false;
        PeriodPanel.IsEnabled = false;
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Format(TextKeys.EventsScanning, days));

        try
        {
            // Reading the logs can take a while, so it runs on a worker thread.
            var diagnosis = await Task.Run(() => EventAnalyzer.Collect(EventSources.CreateDefault(), days));
            _session.Events = diagnosis;
            Result.ShowSections(new EventsViewBuilder().Build(diagnosis));

            var problems = diagnosis.Findings.Count + diagnosis.Problems.Count + diagnosis.Recurring.Count;
            StatusText.Text = Text.Format(TextKeys.EventsDone, problems);
        }
        catch (Exception ex)
        {
            StatusText.Text = string.Empty;
            Result.ShowError(Text.Format(TextKeys.EventsScanFailed, ex.Message));
        }
        finally
        {
            ScanButton.IsEnabled = true;
            PeriodPanel.IsEnabled = true;
        }
    }
}
