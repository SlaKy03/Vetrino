namespace Vetrino.Core.Safety;

/// <summary>How an <see cref="ActionPlan"/> is run.</summary>
public enum ExecutionMode
{
    /// <summary>List what would change and record it in the log, without touching anything.</summary>
    Simulate,

    /// <summary>Ask for confirmation, then make the changes.</summary>
    Apply,
}
