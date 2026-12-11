using System.Text;
using System.Windows;
using Vetrino.App.Theming;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety;

namespace Vetrino.App.Views;

/// <summary>
/// Shows everything a plan is about to change, and what will be skipped and why, and asks to confirm.
/// Cancelling is the default answer.
/// </summary>
public partial class ConfirmWindow : Window
{
    internal ConfirmWindow(string title, IReadOnlyList<PlannedChange> changes)
    {
        InitializeComponent();
        Title = Text.Get(TextKeys.ConfirmTitle);
        TitleText.Text = title;
        ChangesBox.Text = Describe(changes);

        // A change that keeps no backup is said in words above the list, and needs one more tick.
        var warnings = SafetyText.Warnings(changes);
        if (warnings.Count > 0)
        {
            WarningText.Text = string.Join(Environment.NewLine, warnings);
            WarningPanel.Visibility = Visibility.Visible;
            UnderstandBox.Visibility = Visibility.Visible;
            AcceptButton.IsEnabled = false;
        }
    }

    private void OnUnderstandChanged(object sender, RoutedEventArgs e) => AcceptButton.IsEnabled = UnderstandBox.IsChecked == true;

    internal static string Describe(IReadOnlyList<PlannedChange> changes)
    {
        var text = new StringBuilder();

        var ready = changes.Where(c => c.Check.IsReady).ToList();
        if (ready.Count > 0)
        {
            text.AppendLine(Text.Get(TextKeys.SafetyConfirmChanges));
            foreach (var (change, _) in ready)
            {
                text.AppendLine($"  - {SafetyText.DescribeLine(change)}");
            }

            text.AppendLine();
        }

        var skipped = changes.Where(c => !c.Check.IsReady).ToList();
        if (skipped.Count > 0)
        {
            text.AppendLine(Text.Get(TextKeys.SafetyConfirmSkipped));
            foreach (var (change, check) in skipped)
            {
                text.AppendLine($"  - {change.Target}: {SafetyText.Describe(check.SkipOutcome!.Value)}. {check.Reason}");
            }
        }

        return text.ToString().TrimEnd();
    }

    private void OnSourceInitialized(object? sender, EventArgs e) => ThemeManager.StyleTitleBar(this);

    private void OnAcceptClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
