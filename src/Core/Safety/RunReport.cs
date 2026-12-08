namespace Vetrino.Core.Safety;

/// <summary>The outcome of one change in a run.</summary>
public sealed record ChangeResult(ChangeKind Kind, string Target, ChangeOutcome Outcome, string? Detail);

/// <summary>What happened when a plan was run.</summary>
public sealed record RunReport(string Title, ExecutionMode Mode, IReadOnlyList<ChangeResult> Results)
{
    public int Count(ChangeOutcome outcome) => Results.Count(r => r.Outcome == outcome);

    /// <summary>True when the user declined the confirmation.</summary>
    public bool WasCancelled => Results.Any(r => r.Outcome == ChangeOutcome.Cancelled);

    public bool HasFailures => Results.Any(r => r.Outcome == ChangeOutcome.Failed);
}
