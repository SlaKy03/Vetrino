using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.Versioning;

namespace Vetrino.Core.Overview.Windows;

/// <summary>Lists the connected adapters with their IPv4 settings. It only reads; no command is run.</summary>
[SupportedOSPlatform("windows")]
internal static class NetworkReader
{
    public static NetworkInfo Read()
    {
        var adapters = new List<NetworkAdapterInfo>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up
                || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            {
                continue;
            }

            var properties = nic.GetIPProperties();
            var addresses = properties.UnicastAddresses
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => a.Address.ToString())
                .ToList();
            if (addresses.Count == 0)
            {
                continue;
            }

            var gateway = properties.GatewayAddresses
                .Select(g => g.Address)
                .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
            var dns = properties.DnsAddresses
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => a.ToString())
                .ToList();

            adapters.Add(new NetworkAdapterInfo(
                nic.Name,
                nic.Description,
                Mac(nic),
                addresses,
                gateway?.ToString(),
                dns,
                Dhcp(properties),
                nic.Speed > 0 ? nic.Speed : null,
                nic.NetworkInterfaceType == NetworkInterfaceType.Ppp));
        }

        return new NetworkInfo([.. adapters.OrderByDescending(a => a.HasGateway)]);
    }

    private static string? Mac(NetworkInterface nic)
    {
        var bytes = nic.GetPhysicalAddress().GetAddressBytes();
        return bytes.Length == 0 ? null : string.Join('-', bytes.Select(b => b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)));
    }

    private static bool? Dhcp(IPInterfaceProperties properties)
    {
        try
        {
            return properties.GetIPv4Properties().IsDhcpEnabled;
        }
        catch (NetworkInformationException)
        {
            return null;
        }
    }
}
