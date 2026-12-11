using System.Globalization;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Tests.Overview;

public class DashboardBuilderTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SampleSource.Now;
    }

    private static IReadOnlyList<DashboardTile> Build(IOverviewSource source) =>
        new DashboardBuilder(English).Build(OverviewCollector.Collect(source, new FixedClock()));

    private static DashboardTile Tile(IReadOnlyList<DashboardTile> tiles, DashboardTileKind kind) =>
        tiles.Single(t => t.Kind == kind);

    [Fact]
    public void Build_HasTheSevenTilesInOrder_AndLeavesOutWhatTheSourceCannotRead()
    {
        var tiles = Build(new SampleSource());

        Assert.Equal(
            [DashboardTileKind.Computer, DashboardTileKind.Windows, DashboardTileKind.Uptime, DashboardTileKind.Processor, DashboardTileKind.Memory, DashboardTileKind.Disk, DashboardTileKind.Security],
            tiles.Select(t => t.Kind));
    }

    [Fact]
    public void Build_ShowsTheMainFacts()
    {
        var tiles = Build(new SampleSource());

        Assert.Equal("OFFICE-PC", Tile(tiles, DashboardTileKind.Computer).Value);
        Assert.Equal("Dell Inc. · Latitude 5540", Tile(tiles, DashboardTileKind.Computer).Detail);
        Assert.Equal("Windows 11 Pro 24H2", Tile(tiles, DashboardTileKind.Windows).Value);
        Assert.Equal("Build 26100.1", Tile(tiles, DashboardTileKind.Windows).Detail);
        Assert.Equal("2 d 2 h", Tile(tiles, DashboardTileKind.Uptime).Value);
    }

    private static NetworkAdapterInfo Adapter(string name, string address, string? gateway) =>
        new(name, "Test adapter", "AA-BB-CC-DD-EE-FF", [address], gateway, ["192.168.1.1"], true, 1_000_000_000);

    [Fact]
    public void Build_NetworkTileShowsTheAddressOfTheAdapterWithAGateway()
    {
        var source = new SampleSource
        {
            Network = new NetworkInfo([Adapter("vEthernet", "172.20.0.1", null), Adapter("Wi-Fi", "192.168.1.20", "192.168.1.1")]),
        };

        var tiles = Build(source);

        var network = Tile(tiles, DashboardTileKind.Network);
        Assert.Equal("192.168.1.20", network.Value);
        Assert.Equal("Wi-Fi · gateway 192.168.1.1", network.Detail);
        Assert.Equal(RowLevel.Normal, network.Level);
    }

    [Fact]
    public void Build_NetworkTileWithoutAGatewayOrAdapterIsAWarning()
    {
        var noGateway = Tile(Build(new SampleSource { Network = new NetworkInfo([Adapter("Ethernet", "169.254.3.4", null)]) }), DashboardTileKind.Network);
        var none = Tile(Build(new SampleSource { Network = new NetworkInfo([]) }), DashboardTileKind.Network);

        Assert.Equal(RowLevel.Warning, noGateway.Level);
        Assert.Equal("Ethernet · no gateway", noGateway.Detail);
        Assert.Equal("Not connected", none.Value);
        Assert.Equal(RowLevel.Warning, none.Level);
    }

    [Theory]
    [InlineData(true, "Needed", RowLevel.Warning)]
    [InlineData(false, "Not needed", RowLevel.Good)]
    public void Build_RestartTileFollowsTheFlag(bool pending, string value, RowLevel level)
    {
        var tile = Tile(Build(new SampleSource { RestartPending = pending }), DashboardTileKind.Restart);

        Assert.Equal(value, tile.Value);
        Assert.Equal(level, tile.Level);
    }

    [Fact]
    public void Build_ProcessorAndMemoryTilesShowTheMainFacts()
    {
        var tiles = Build(new SampleSource());

        var cpu = Tile(tiles, DashboardTileKind.Processor);
        Assert.Equal("Intel Core i7", cpu.Value);
        Assert.Equal("8 cores · 12 threads", cpu.Detail);

        var memory = Tile(tiles, DashboardTileKind.Memory);
        Assert.Contains(" of ", memory.Value, StringComparison.Ordinal);
        Assert.NotNull(memory.Fraction);
        Assert.InRange(memory.Fraction!.Value, 0, 1);
    }

    [Fact]
    public void Build_DiskTileShowsFreeSpaceAndUsedShare()
    {
        var disk = Tile(Build(new SampleSource()), DashboardTileKind.Disk);

        Assert.Equal("200 GB free", disk.Value);
        Assert.Equal("of 500 GB · 60% used", disk.Detail);
        Assert.Equal(0.6, disk.Fraction!.Value, 3);
        Assert.Equal(RowLevel.Normal, disk.Level);
    }

    [Fact]
    public void Build_AlmostFullDiskIsAWarning()
    {
        var source = new SampleSource { Volumes = [new Volume(@"C:\", null, "NTFS", 100L * 1024 * 1024 * 1024, 5L * 1024 * 1024 * 1024)] };

        Assert.Equal(RowLevel.Warning, Tile(Build(source), DashboardTileKind.Disk).Level);
    }

    [Fact]
    public void Build_SecurityTileCountsChecks()
    {
        var ok = Tile(Build(new SampleSource()), DashboardTileKind.Security);
        Assert.Equal("All checks OK", ok.Value);
        Assert.Equal(RowLevel.Good, ok.Level);

        var source = new SampleSource
        {
            Security =
            [
                new SecurityCheck(SecurityCheckKind.Antivirus, SecurityStatus.Ok, null),
                new SecurityCheck(SecurityCheckKind.Firewall, SecurityStatus.Warning, null),
            ],
        };
        var warning = Tile(Build(source), DashboardTileKind.Security);
        Assert.Equal("1 need attention", warning.Value);
        Assert.Equal("1 of 2 checks OK", warning.Detail);
        Assert.Equal(RowLevel.Warning, warning.Level);
    }

    [Fact]
    public void Build_LeavesOutTilesWhoseSectionCouldNotBeRead()
    {
        var tiles = Build(new FailingSource());

        Assert.DoesNotContain(tiles, t => t.Kind is DashboardTileKind.Disk or DashboardTileKind.Windows or DashboardTileKind.Uptime);
        Assert.Contains(tiles, t => t.Kind == DashboardTileKind.Computer);
    }
}
