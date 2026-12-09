using System.Windows;
using Vetrino.App.Views;
using Vetrino.Core.Safety;

namespace Vetrino.App;

/// <summary>
/// Asks for confirmation in a dialog. The runner works on a background thread, so the dialog is
/// opened on the window's thread and the runner waits until it is closed.
/// </summary>
internal sealed class WindowConfirmationPrompt(Window? owner) : IConfirmationPrompt
{
    public bool Confirm(string title, IReadOnlyList<PlannedChange> changes) =>
        Application.Current.Dispatcher.Invoke(() => new ConfirmWindow(title, changes) { Owner = owner }.ShowDialog() == true);
}
