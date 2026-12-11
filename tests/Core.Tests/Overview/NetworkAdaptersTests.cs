using System.Globalization;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Tests.Overview;

public class NetworkAdaptersTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static NetworkAdapterInfo Adapter(
        string name,
        string address,
        string? gateway = null,
        string description = "Test adapter",
        string mac = "3C-58-C2-1A-9B-07",
        bool pointToPoint = false)
    {
        string[] dns = gateway is null ? [] : [gateway];
        return new NetworkAdapterInfo(name, description, mac, [address], gateway, dns, true, 1_000_000_000, pointToPoint);
    }

    private static ViewSection Network(params NetworkAdapterInfo[] adapters)
    {
        var overview = OverviewCollector.Collect(new SampleSource { Network = new NetworkInfo(adapters) }, new FixedClock());
        return new OverviewViewBuilder(English).Build(overview).Single(s => s.Title == "Network");
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SampleSource.Now;
    }

    [Theory]
    [InlineData("VMware Network Adapter VMnet1", "VMware Virtual Ethernet Adapter for VMnet1", "00-50-56-C0-00-01")]
    [InlineData("vEthernet (WSL)", "Hyper-V Virtual Ethernet Adapter", "00-15-5D-4C-21-0A")]
    [InlineData("Ethernet 2", "VirtualBox Host-Only Ethernet Adapter", "0A-00-27-00-00-0B")]
    [InlineData("Local Area Connection", "TAP-Windows Adapter V9", "00-FF-AA-BB-CC-DD")]
    [InlineData("Work", "Contoso VPN Virtual Miniport Adapter", null)]
    [InlineData("Ethernet 3", "Intel(R) 82574L Gigabit Network Connection", "00-0C-29-12-34-56")]
    [InlineData("Ethernet 4", "Intel(R) 82574L Gigabit Network Connection", "08-00-27-12-34-56")]
    public void IsVirtual_RecognisesAdaptersMadeBySoftware(string name, string description, string? mac)
    {
        var adapter = new NetworkAdapterInfo(name, description, mac, ["10.0.0.5"], null, [], true, 1_000_000_000);

        Assert.True(adapter.IsVirtual);
    }

    [Theory]
    [InlineData("Ethernet", "Realtek USB GbE Family Controller", "38-22-E2-E9-2B-DC")]
    [InlineData("Wi-Fi", "Intel(R) Wi-Fi 6E AX211 160MHz", "3C-58-C2-1A-9B-07")]
    [InlineData("Ethernet", "Intel(R) Ethernet Connection I219-LM", null)]
    public void IsVirtual_LeavesTheCardsOfThePcAlone(string name, string description, string? mac)
    {
        var adapter = new NetworkAdapterInfo(name, description, mac, ["10.0.0.5"], "10.0.0.1", [], true, 1_000_000_000);

        Assert.False(adapter.IsVirtual);
    }

    [Fact]
    public void IsVirtual_ADialUpOrVpnConnectionOfWindowsCounts()
    {
        Assert.True(Adapter("Office", "10.8.0.2", pointToPoint: true).IsVirtual);
    }

    [Fact]
    public void Primary_IsTheCardWithAGateway_EvenWhenAVirtualAdapterComesFirst()
    {
        var vpn = Adapter("Office", "10.8.0.2", "10.8.0.1", "Contoso VPN Virtual Miniport Adapter");
        var wifi = Adapter("Wi-Fi", "192.168.1.20", "192.168.1.1");

        Assert.Equal("Wi-Fi", new NetworkInfo([vpn, wifi]).Primary?.Name);
    }

    [Fact]
    public void Primary_InsideAVirtualMachine_IsTheVirtualAdapterWithAGateway()
    {
        var guest = Adapter("Ethernet0", "192.168.15.128", "192.168.15.2", "Intel(R) 82574L Gigabit Network Connection", "00-0C-29-12-34-56");
        var hostOnly = Adapter("Ethernet1", "192.168.182.128", null, "Intel(R) 82574L Gigabit Network Connection", "00-0C-29-12-34-60");

        Assert.Equal("Ethernet0", new NetworkInfo([hostOnly, guest]).Primary?.Name);
    }

    [Fact]
    public void Primary_WithoutAGateway_IsTheFirstCard()
    {
        var virtualOne = Adapter("vEthernet", "172.20.0.1", null, "Hyper-V Virtual Ethernet Adapter");
        var cable = Adapter("Ethernet", "169.254.3.4");

        Assert.Equal("Ethernet", new NetworkInfo([virtualOne, cable]).Primary?.Name);
    }

    [Fact]
    public void Build_NetworkSection_PutsTheMainConnectionFirstThenTheCardsThenFoldsTheVirtualAdapters()
    {
        var vmnet = Adapter("VMnet1", "192.168.182.1", null, "VMware Virtual Ethernet Adapter for VMnet1", "00-50-56-C0-00-01");
        var wifi = Adapter("Wi-Fi", "192.168.1.20", "192.168.1.1", "Intel AX211");
        var cable = Adapter("Ethernet", "10.0.10.124", "10.0.10.1", "Realtek USB GbE Family Controller", "38-22-E2-E9-2B-DC");
        var wsl = Adapter("vEthernet (WSL)", "172.24.64.1", null, "Hyper-V Virtual Ethernet Adapter", "00-15-5D-4C-21-0A");

        var network = Network(vmnet, cable, wifi, wsl);

        Assert.Equal(["Ethernet", "Wi-Fi"], network.Groups.Select(g => g.Title));
        Assert.Equal(["VMnet1", "vEthernet (WSL)"], network.FoldedGroups.Select(g => g.Title));
        Assert.Equal("Virtual adapters (2)", network.FoldedTitle);
        Assert.Equal("Main connection", network.Groups[0].Badge);
        Assert.Null(network.Groups[1].Badge);
        Assert.All(network.FoldedGroups, g => Assert.Null(g.Badge));
    }

    [Fact]
    public void Build_NetworkSection_AGroupHasTheAddressInItsHeaderAndTheRestAsRows()
    {
        var cable = Adapter("Ethernet", "10.0.10.124", "10.0.10.1", "Realtek USB GbE Family Controller", "38-22-E2-E9-2B-DC");

        var group = Assert.Single(Network(cable).Groups);

        Assert.Equal("Ethernet", group.Title);
        Assert.Equal("10.0.10.124", group.Value);
        Assert.Equal("Realtek USB GbE Family Controller", group.Detail);
        Assert.Equal(["Default gateway", "DNS servers", "MAC address", "Address from DHCP", "Link speed"], group.Rows.Select(r => r.Label));
        Assert.Equal("1,000 Mbit/s", group.Rows.Single(r => r.Label == "Link speed").Value);

        // The MAC address is the only detail row: the window shows it under the name, not among the figures.
        Assert.Equal(["MAC address"], group.Rows.Where(r => r.IsDetail).Select(r => r.Label));
        Assert.Equal("38-22-E2-E9-2B-DC", group.Rows.Single(r => r.IsDetail).Value);
    }

    [Fact]
    public void Build_NetworkSection_AdapterWithoutAGatewayHasNoGatewayRow_AndANameThatIsItsModelHasNoDetail()
    {
        var adapter = Adapter("Intel Wi-Fi", "192.168.1.20", null, "Intel Wi-Fi");

        var group = Assert.Single(Network(adapter).Groups);

        Assert.Null(group.Detail);
        Assert.DoesNotContain(group.Rows, r => r.Label == "Default gateway");
    }

    [Fact]
    public void Build_NetworkSection_AloneOrWithoutAGateway_HasNoMainConnectionBadge()
    {
        var alone = Network(Adapter("Wi-Fi", "192.168.1.20", "192.168.1.1"));
        var noGateway = Network(Adapter("Ethernet", "169.254.3.4"), Adapter("Wi-Fi", "169.254.8.9"));

        Assert.Null(Assert.Single(alone.Groups).Badge);
        Assert.All(noGateway.Groups, g => Assert.Null(g.Badge));
    }

    [Fact]
    public void Build_NetworkSection_WithoutVirtualAdapters_HasNothingFolded()
    {
        var network = Network(Adapter("Wi-Fi", "192.168.1.20", "192.168.1.1"));

        Assert.Empty(network.FoldedGroups);
        Assert.Null(network.FoldedTitle);
    }

    [Fact]
    public void Build_NetworkSection_KeepsTheSameFactsAsFlatRowsInTheOrderShown()
    {
        var vmnet = Adapter("VMnet1", "192.168.182.1", null, "VMware Virtual Ethernet Adapter for VMnet1", "00-50-56-C0-00-01");
        var cable = Adapter("Ethernet", "10.0.10.124", "10.0.10.1", "Realtek USB GbE Family Controller");

        var rows = Network(vmnet, cable).Rows;

        var adapters = rows.Where(r => r.Label == "Adapter").Select(r => r.Value);
        Assert.Equal(["Ethernet (Realtek USB GbE Family Controller)", "VMnet1 (VMware Virtual Ethernet Adapter for VMnet1)"], adapters);
        Assert.Equal(["10.0.10.124", "192.168.182.1"], rows.Where(r => r.Label == "IPv4 address").Select(r => r.Value));
    }

    [Fact]
    public void Build_NoNetworkSource_HasNoGroups()
    {
        var sections = new OverviewViewBuilder(English).Build(OverviewCollector.Collect(new SampleSource(), new FixedClock()));

        Assert.All(sections, s => Assert.Empty(s.Groups));
    }

    [Fact]
    public void Build_NoConnectedAdapter_HasNoGroups()
    {
        var network = Network();

        Assert.Empty(network.Groups);
        Assert.Equal("No connected adapter has an IPv4 address.", Assert.Single(network.Rows).Value);
    }
}
