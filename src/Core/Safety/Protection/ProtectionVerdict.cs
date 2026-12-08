namespace Vetrino.Core.Safety.Protection;

/// <summary>Whether a path or registry key may be deleted, and why not.</summary>
public readonly record struct ProtectionVerdict
{
    private ProtectionVerdict(bool isAllowed, string? reason)
    {
        IsAllowed = isAllowed;
        Reason = reason;
    }

    public static ProtectionVerdict Allowed { get; } = new(true, null);

    public bool IsAllowed { get; }

    /// <summary>Translated explanation when the target is protected.</summary>
    public string? Reason { get; }

    public static ProtectionVerdict Blocked(string reason) => new(false, reason);
}
