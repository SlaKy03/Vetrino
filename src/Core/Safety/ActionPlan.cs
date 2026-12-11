using Vetrino.Core.Localization;

namespace Vetrino.Core.Safety;

/// <summary>A named list of changes that are shown, confirmed and run together.</summary>
public sealed class ActionPlan
{
    public ActionPlan(string title, IEnumerable<IChange> changes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(changes);

        Title = title;
        Changes = [.. changes];
    }

    /// <summary>What the action does, in the user's words, for example "Remove leftovers".</summary>
    public string Title { get; }

    public IReadOnlyList<IChange> Changes { get; }

    /// <summary>
    /// For a plan whose steps build on each other: after a step fails, the steps that follow are skipped instead
    /// of being tried on a PC that is not in the state they expect. Steps that put the PC back
    /// (<see cref="IRestoreStep"/>) still run.
    /// </summary>
    public bool StopsAtFirstFailure { get; init; }

    /// <summary>Checks every change without touching anything.</summary>
    public IReadOnlyList<PlannedChange> Preview() =>
        [.. Changes.Select(change => new PlannedChange(change, SafeCheck(change)))];

    /// <summary>
    /// Checks one change. A check that throws (for example access denied while looking at a registry key)
    /// means the change cannot be verified, so it is blocked with the reason instead of stopping the whole plan.
    /// </summary>
    public static ChangeCheck SafeCheck(IChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        try
        {
            return change.Check();
        }
        catch (Exception ex)
        {
            return ChangeCheck.Blocked(Text.Format(TextKeys.SafetyReasonCheckFailed, ex.Message));
        }
    }
}

/// <summary>A change together with the result of its check.</summary>
public sealed record PlannedChange(IChange Change, ChangeCheck Check);
