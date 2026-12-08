namespace Vetrino.Core.Safety;

/// <summary>
/// A single change to the system. Changes never run by themselves: they are
/// collected in an <see cref="ActionPlan"/> and run by <see cref="ActionRunner"/>,
/// which handles simulation, confirmation and the action log.
/// </summary>
public interface IChange
{
    ChangeKind Kind { get; }

    /// <summary>What the change touches, for example a full path or a registry key.</summary>
    string Target { get; }

    /// <summary>
    /// Checks the safety rules and the current state without changing anything.
    /// Called when the plan is shown and again right before <see cref="Apply"/>.
    /// </summary>
    ChangeCheck Check();

    /// <summary>
    /// Makes the change. Throws when it fails. Returns an optional detail for the
    /// log, for example where the backup was saved.
    /// </summary>
    string? Apply();
}
