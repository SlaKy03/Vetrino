namespace Vetrino.Core.Safety.Logging;

/// <summary>
/// One line of the action log: a single change of a run, simulated or real.
/// </summary>
/// <param name="Time">When the outcome was recorded.</param>
/// <param name="RunId">Groups the entries of the same run.</param>
/// <param name="Action">Title of the plan.</param>
/// <param name="Mode">Simulation or real run.</param>
/// <param name="Kind">What kind of change it was.</param>
/// <param name="Target">What the change touched.</param>
/// <param name="Outcome">What happened.</param>
/// <param name="Detail">Reason, error message or backup location.</param>
public sealed record ActionLogEntry(
    DateTimeOffset Time,
    string RunId,
    string Action,
    ExecutionMode Mode,
    ChangeKind Kind,
    string Target,
    ChangeOutcome Outcome,
    string? Detail);
