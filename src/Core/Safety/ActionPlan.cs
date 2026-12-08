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

    /// <summary>Checks every change without touching anything.</summary>
    public IReadOnlyList<PlannedChange> Preview() =>
        [.. Changes.Select(change => new PlannedChange(change, change.Check()))];
}

/// <summary>A change together with the result of its check.</summary>
public sealed record PlannedChange(IChange Change, ChangeCheck Check);
