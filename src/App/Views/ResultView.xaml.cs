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

    /// <summary>
    /// Shows elements the page builds itself, such as cards with buttons. <paramref name="keepScroll"/>
    /// keeps the reader where they were, for a list redrawn after one of its buttons was used.
    /// </summary>
    public void ShowElements(IEnumerable<UIElement> elements, bool keepScroll = false)
    {
        SectionsPanel.Children.Clear();
        foreach (var element in elements)
        {
            SectionsPanel.Children.Add(element);
        }

        if (!keepScroll)
        {
            ResultsState.ScrollToTop();
        }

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
