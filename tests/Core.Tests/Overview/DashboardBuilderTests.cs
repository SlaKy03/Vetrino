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
    public void Build_HasTheEightTilesInOrder()
    {
        var tiles = Build(new SampleSource());

        Assert.Equal(
            [DashboardTileKind.Computer, DashboardTileKind.Windows, DashboardTileKind.Uptime, DashboardTileKind.Processor, DashboardTileKind.Memory, DashboardTileKind.Disk, DashboardTileKind.Security, DashboardTileKind.Startup],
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
        Assert.Equal("1 item(s)", Tile(tiles, DashboardTileKind.Startup).Value);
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
