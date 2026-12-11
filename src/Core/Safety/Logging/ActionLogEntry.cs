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
/// <param name="User">The account that ran Vetrino; missing in lines written before it was recorded.</param>
/// <param name="Computer">The name of the PC.</param>
/// <param name="Version">The version of Vetrino that made the change.</param>
public sealed record ActionLogEntry(
    DateTimeOffset Time,
    string RunId,
    string Action,
    ExecutionMode Mode,
    ChangeKind Kind,
    string Target,
    ChangeOutcome Outcome,
    string? Detail,
    string? User = null,
    string? Computer = null,
    string? Version = null);

/// <summary>Who made a change, where and with which Vetrino: written on every line of the action log.</summary>
public sealed record LogStamp(string User, string Computer, string Version)
{
    /// <summary>This process: its account (with the domain), the PC name and the version of Vetrino.</summary>
    public static LogStamp Current { get; } = new(
        string.IsNullOrEmpty(Environment.UserDomainName) ? Environment.UserName : $"{Environment.UserDomainName}\\{Environment.UserName}",
        Environment.MachineName,
        AppInfo.Version);
}
