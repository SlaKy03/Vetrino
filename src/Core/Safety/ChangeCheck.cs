namespace Vetrino.Core.Safety;

/// <summary>
/// Result of checking a change before it runs: ready, or skipped with an
/// outcome (<see cref="ChangeOutcome.Blocked"/> or <see cref="ChangeOutcome.NotFound"/>)
/// and a reason the user can read.
/// </summary>
public readonly record struct ChangeCheck
{
    private ChangeCheck(ChangeOutcome? skipOutcome, string? reason)
    {
        SkipOutcome = skipOutcome;
        Reason = reason;
    }

    /// <summary>The change can run.</summary>
    public static ChangeCheck Ready { get; } = new(null, null);

    /// <summary>Null when the change can run, otherwise why it is skipped.</summary>
    public ChangeOutcome? SkipOutcome { get; }

    /// <summary>Explanation for a skipped change, already translated.</summary>
    public string? Reason { get; }

    public bool IsReady => SkipOutcome is null;

    public static ChangeCheck Blocked(string reason) => new(ChangeOutcome.Blocked, reason);

    public static ChangeCheck NotFound(string? reason = null) => new(ChangeOutcome.NotFound, reason);
}
