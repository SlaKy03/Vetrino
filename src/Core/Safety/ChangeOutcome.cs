namespace Vetrino.Core.Safety;

/// <summary>What happened to a single change.</summary>
public enum ChangeOutcome
{
    /// <summary>Simulation: the change would have been made.</summary>
    Simulated,

    /// <summary>The change was made.</summary>
    Applied,

    /// <summary>The change was refused by a safety rule and nothing was touched.</summary>
    Blocked,

    /// <summary>The target does not exist, so there was nothing to do.</summary>
    NotFound,

    /// <summary>The user did not confirm, so nothing was touched.</summary>
    Cancelled,

    /// <summary>The change was attempted and failed.</summary>
    Failed,
}
