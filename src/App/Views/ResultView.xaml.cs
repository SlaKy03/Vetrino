using System.Windows;
using System.Windows.Controls;
using Vetrino.Core.Overview;

namespace Vetrino.App.Views;

/// <summary>
/// Area below a page header that shows one of four states: not run yet, working,
/// failed (with a retry button) or the result sections.
/// </summary>
public partial class ResultView : UserControl
{
    public ResultView()
    {
        InitializeComponent();
    }

    /// <summary>Raised when the user presses the retry button of the error state.</summary>
    public event EventHandler? RetryRequested;

    public void ShowEmpty(string text)
    {
        EmptyText.Text = text;
        Show(EmptyState);
    }

    public void ShowLoading(string text)
    {
        LoadingText.Text = text;
        Show(LoadingState);
    }

    public void ShowError(string message)
    {
        ErrorText.Text = message;
        Show(ErrorState);
    }

    public void ShowSections(IReadOnlyList<ViewSection> sections)
    {
        SectionCards.Fill(SectionsPanel, sections);
        ResultsState.ScrollToTop();
        Show(ResultsState);
    }

    private void Show(UIElement visible)
    {
        foreach (var element in new UIElement[] { EmptyState, LoadingState, ErrorState, ResultsState })
        {
            element.Visibility = ReferenceEquals(element, visible) ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void OnRetryClick(object sender, RoutedEventArgs e) => RetryRequested?.Invoke(this, EventArgs.Empty);
}
