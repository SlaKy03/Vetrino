using Vetrino.Core.Safety;

namespace Vetrino.Core.Cleanup;

/// <summary>
/// A change that cannot be made right now, for example cleaning the Windows Update downloads while Windows waits
/// for a restart. It is always blocked with its reason, so the plan and the log say why instead of doing nothing.
/// </summary>
public sealed class RefusedChange(ChangeKind kind, string target, string reason) : IChange
{
    public ChangeKind Kind { get; } = kind;

    public string Target { get; } = target;

    public ChangeCheck Check() => ChangeCheck.Blocked(reason);

    public string? Apply() => throw new InvalidOperationException(reason);
}
