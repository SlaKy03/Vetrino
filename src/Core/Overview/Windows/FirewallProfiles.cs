namespace Vetrino.Core.Overview.Windows;

/// <summary>
/// The three firewall profiles and where Windows keeps their on/off switch. A Group Policy setting
/// (<c>SOFTWARE\Policies\Microsoft\WindowsFirewall</c>) wins over the local one; the local key calls
/// the private profile "StandardProfile", the policy key "PrivateProfile".
/// </summary>
internal static class FirewallProfiles
{
    public const string LocalKey = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy";

    public const string PolicyKey = @"SOFTWARE\Policies\Microsoft\WindowsFirewall";

    public static readonly IReadOnlyList<(string Name, string LocalProfile, string PolicyProfile)> All =
    [
        ("Domain", "DomainProfile", "DomainProfile"),
        ("Private", "StandardProfile", "PrivateProfile"),
        ("Public", "PublicProfile", "PublicProfile"),
    ];

    /// <summary>True when the profile is off: the policy value if there is one, otherwise the local value.</summary>
    public static bool IsOff(int? policyValue, int? localValue) => (policyValue ?? localValue) == 0;
}
