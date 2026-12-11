namespace Vetrino.Core.Overview;

/// <summary>
/// One network adapter that is connected and has an IPv4 address. IPv6 is left out on purpose: it is long, rarely
/// what a technician is after, and hides the address that matters.
/// </summary>
/// <param name="Name">Name shown in Windows, for example "Ethernet" or "Wi-Fi".</param>
/// <param name="Description">The adapter model.</param>
/// <param name="MacAddress">Physical address, six pairs of hex digits, or <c>null</c> when the adapter has none.</param>
/// <param name="IPv4Addresses">Addresses of this PC on the adapter.</param>
/// <param name="Gateway">The IPv4 default gateway, if the adapter has one.</param>
/// <param name="DnsServers">IPv4 DNS servers.</param>
/// <param name="DhcpEnabled">Whether the address comes from a DHCP server; <c>null</c> when Windows does not say.</param>
/// <param name="SpeedBitsPerSecond">Link speed, or <c>null</c> when unknown.</param>
/// <param name="IsPointToPoint">True for a dial-up or VPN connection made in Windows, which has no physical card.</param>
public sealed record NetworkAdapterInfo(
    string Name,
    string Description,
    string? MacAddress,
    IReadOnlyList<string> IPv4Addresses,
    string? Gateway,
    IReadOnlyList<string> DnsServers,
    bool? DhcpEnabled,
    long? SpeedBitsPerSecond,
    bool IsPointToPoint = false)
{
    /// <summary>True for the adapter that reaches the outside: the one with a default gateway.</summary>
    public bool HasGateway => !string.IsNullOrEmpty(Gateway);

    /// <summary>
    /// True when the adapter looks made by software (a virtual machine, a container, a VPN) and not a card of the
    /// PC. Only a hint, see <see cref="VirtualAdapters"/>.
    /// </summary>
    public bool IsVirtual => IsPointToPoint || VirtualAdapters.Looks(Name, Description, MacAddress);
}

/// <summary>The connected adapters of the PC, the one with a gateway first. Read with .NET: no command is run.</summary>
public sealed record NetworkInfo(IReadOnlyList<NetworkAdapterInfo> Adapters)
{
    /// <summary>
    /// The adapter the PC reaches the network through: the first card with a gateway, then the first adapter with
    /// one (a PC inside a virtual machine has only virtual adapters), then the first card, then the first adapter.
    /// </summary>
    public NetworkAdapterInfo? Primary =>
        Adapters.FirstOrDefault(a => a.HasGateway && !a.IsVirtual)
        ?? Adapters.FirstOrDefault(a => a.HasGateway)
        ?? Adapters.FirstOrDefault(a => !a.IsVirtual)
        ?? Adapters.FirstOrDefault();
}
