using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Vetrino.Core.Overview.Windows;

/// <summary>
/// Reads the security status. A check that cannot be read (often because it needs
/// administrator rights) is reported as unknown, never as a problem of the PC.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class SecurityReader
{
    public static IReadOnlyList<SecurityCheck> Read() =>
    [
        Safe(SecurityCheckKind.Antivirus, ReadAntivirus),
        Safe(SecurityCheckKind.Firewall, ReadFirewall),
        Safe(SecurityCheckKind.UserAccountControl, ReadUac),
        Safe(SecurityCheckKind.SecureBoot, ReadSecureBoot),
        Safe(SecurityCheckKind.Tpm, ReadTpm),
        Safe(SecurityCheckKind.BitLocker, ReadBitLocker),
    ];

    private static SecurityCheck Safe(SecurityCheckKind kind, Func<SecurityCheck> read)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new SecurityCheck(kind, SecurityStatus.Unknown, null);
        }
    }

    private static SecurityCheck ReadAntivirus()
    {
        var products = Wmi.Query("SELECT displayName, productState FROM AntiVirusProduct", @"root\SecurityCenter2");
        var protecting = new List<string>();
        var others = new List<string>();
        foreach (var product in products)
        {
            var name = product.GetString("displayName") ?? "?";
            var state = SecurityCenterState.Decode(product.GetLong("productState") ?? 0);
            (state is { IsEnabled: true, IsUpToDate: true } ? protecting : others).Add(name);
        }

        return protecting.Count > 0
            ? new SecurityCheck(SecurityCheckKind.Antivirus, SecurityStatus.Ok, string.Join(", ", protecting))
            : new SecurityCheck(SecurityCheckKind.Antivirus, SecurityStatus.Warning, others.Count > 0 ? string.Join(", ", others) : null);
    }

    private static SecurityCheck ReadFirewall()
    {
        using var local = Registry.LocalMachine.OpenSubKey(FirewallProfiles.LocalKey)
            ?? throw new InvalidOperationException("No firewall policy.");
        using var policy = Registry.LocalMachine.OpenSubKey(FirewallProfiles.PolicyKey);

        var off = new List<string>();
        foreach (var (name, localProfile, policyProfile) in FirewallProfiles.All)
        {
            using var localKey = local.OpenSubKey(localProfile);
            using var policyKey = policy?.OpenSubKey(policyProfile);
            if (FirewallProfiles.IsOff(policyKey?.GetValue("EnableFirewall") as int?, localKey?.GetValue("EnableFirewall") as int?))
            {
                off.Add(name);
            }
        }

        return off.Count == 0
            ? new SecurityCheck(SecurityCheckKind.Firewall, SecurityStatus.Ok, null)
            : new SecurityCheck(SecurityCheckKind.Firewall, SecurityStatus.Warning, string.Join(", ", off));
    }

    private static SecurityCheck ReadUac()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System")
            ?? throw new InvalidOperationException("No policy key.");

        return key.GetValue("EnableLUA") is int value
            ? new SecurityCheck(SecurityCheckKind.UserAccountControl, value == 0 ? SecurityStatus.Warning : SecurityStatus.Ok, null)
            : new SecurityCheck(SecurityCheckKind.UserAccountControl, SecurityStatus.Unknown, null);
    }

    private static SecurityCheck ReadSecureBoot()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");

        // No key: the PC starts in legacy BIOS mode, so Secure Boot does not apply.
        return key?.GetValue("UEFISecureBootEnabled") is int value
            ? new SecurityCheck(SecurityCheckKind.SecureBoot, value == 1 ? SecurityStatus.Ok : SecurityStatus.Warning, null)
            : new SecurityCheck(SecurityCheckKind.SecureBoot, SecurityStatus.Unknown, null);
    }

    private static SecurityCheck ReadTpm()
    {
        var tpm = Wmi.Query("SELECT IsEnabled_InitialValue, SpecVersion FROM Win32_Tpm", @"root\cimv2\Security\MicrosoftTpm").FirstOrDefault();
        if (tpm is null)
        {
            return new SecurityCheck(SecurityCheckKind.Tpm, SecurityStatus.Warning, null);
        }

        var version = tpm.GetString("SpecVersion")?.Split(',')[0].Trim();
        var enabled = tpm.Get("IsEnabled_InitialValue") is not false;
        return new SecurityCheck(SecurityCheckKind.Tpm, enabled ? SecurityStatus.Ok : SecurityStatus.Warning, version);
    }

    private static SecurityCheck ReadBitLocker()
    {
        var drive = Path.GetPathRoot(Environment.SystemDirectory)?.TrimEnd('\\');
        var volumes = Wmi.Query("SELECT DriveLetter, ProtectionStatus FROM Win32_EncryptableVolume", @"root\cimv2\Security\MicrosoftVolumeEncryption");
        var system = volumes.FirstOrDefault(v => string.Equals(v.GetString("DriveLetter"), drive, StringComparison.OrdinalIgnoreCase));
        if (system is null)
        {
            return new SecurityCheck(SecurityCheckKind.BitLocker, SecurityStatus.Unknown, null);
        }

        return new SecurityCheck(SecurityCheckKind.BitLocker, system.GetInt("ProtectionStatus") == 1 ? SecurityStatus.Ok : SecurityStatus.Warning, drive);
    }
}
