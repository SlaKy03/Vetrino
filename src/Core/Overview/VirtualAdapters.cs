namespace Vetrino.Core.Overview;

/// <summary>
/// Tells the adapters made by software (virtual machines, containers, VPN clients) from the network cards of
/// the PC. Names and address ranges are only hints: the answer decides how the Overview groups the adapters,
/// nothing else, so a wrong guess costs a click and never hides an address.
/// </summary>
internal static class VirtualAdapters
{
    // Words found in the name or the model of an adapter made by software.
    private static readonly string[] NameHints =
    [
        "Virtual",
        "VMware",
        "VMnet",
        "Hyper-V",
        "vEthernet",
        "TAP-Windows",
        "Wintun",
        "WireGuard",
        "OpenVPN",
        "VPN",
        "Tailscale",
        "ZeroTier",
        "Npcap",
        "Docker",
        "Parallels",
        "Hamachi",
    ];

    // The first three bytes of the physical address that VMware, VirtualBox, Hyper-V and Parallels give to their adapters.
    private static readonly string[] MacPrefixes =
    [
        "00-50-56",
        "00-0C-29",
        "00-05-69",
        "00-1C-14",
        "08-00-27",
        "00-15-5D",
        "00-1C-42",
    ];

    public static bool Looks(string name, string description, string? macAddress)
    {
        foreach (var hint in NameHints)
        {
            if (name.Contains(hint, StringComparison.OrdinalIgnoreCase) || description.Contains(hint, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return macAddress is not null && MacPrefixes.Any(prefix => macAddress.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }
}
