namespace Vetrino.Core.Safety;

/// <summary>
/// Asks the user to confirm a plan. The window and the command line each have
/// their own implementation.
/// </summary>
public interface IConfirmationPrompt
{
    /// <summary>
    /// Shows every change of the plan, including the ones that will be skipped and
    /// why, and returns true only if the user explicitly confirms.
    /// </summary>
    bool Confirm(string title, IReadOnlyList<PlannedChange> changes);
}
