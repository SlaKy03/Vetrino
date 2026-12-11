using System.Globalization;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Tests.Overview;

public class BatteryTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static BatteryUnit Unit(long? design = 50_000, long? full = 42_500, long? current = 21_250, int? cycles = 312, BatteryState state = BatteryState.Discharging, string? chemistry = "LION") =>
        new("DELL 9JM71", "SMP", chemistry, design, full, current, cycles, state);

    private static IReadOnlyList<ViewSection> Sections(IOverviewSource source) =>
        new OverviewViewBuilder(English).Build(OverviewCollector.Collect(source));

    private static ViewSection? BatterySection(IOverviewSource source) =>
        Sections(source).FirstOrDefault(s => s.Title == "Battery");

    [Fact]
    public void Unit_WorksOutHealthAndCharge()
    {
        var unit = Unit();

        Assert.Equal(85, unit.HealthPercent);
        Assert.Equal(50, unit.ChargePercent);
    }

    [Theory]
    [InlineData(null, 40_000L)]
    [InlineData(0L, 40_000L)]
    [InlineData(50_000L, null)]
    public void Unit_WithoutBothCapacities_HasNoHealth(long? design, long? full)
    {
        Assert.Null(Unit(design, full).HealthPercent);
    }

    [Fact]
    public void Unit_HealthAboveOneHundredIsCapped()
    {
        Assert.Equal(100, Unit(40_000, 41_000).HealthPercent);
    }

    [Fact]
    public void Info_WeighsSeveralBatteriesByCapacity()
    {
        var info = new BatteryInfo([Unit(40_000, 20_000, 10_000), Unit(10_000, 10_000, 10_000)]);

        Assert.Equal(60, info.HealthPercent);
        Assert.Equal(67, info.ChargePercent);
    }

    [Fact]
    public void Info_StateIsTheFirstKnownOne()
    {
        var info = new BatteryInfo([Unit(state: BatteryState.Unknown), Unit(state: BatteryState.Charging)]);

        Assert.Equal(BatteryState.Charging, info.State);
    }

    [Theory]
    [InlineData("LION", "Lithium-ion")]
    [InlineData("LiP", "Lithium polymer")]
    [InlineData("NiMH", "Nickel metal hydride")]
    public void Chemistry_KnownCodesAreNamed(string code, string expected)
    {
        var source = new SampleSource { Battery = new BatteryInfo([Unit(chemistry: code)]) };

        Assert.Equal(expected, BatterySection(source)!.Rows.First(r => r.Label == "Battery type").Value);
    }

    [Fact]
    public void Chemistry_UnknownCodeIsShownAsReported()
    {
        var source = new SampleSource { Battery = new BatteryInfo([Unit(chemistry: "XYZ1")]) };

        Assert.Equal("XYZ1", BatterySection(source)!.Rows.First(r => r.Label == "Battery type").Value);
    }

    [Fact]
    public void Section_ShowsCapacitiesHealthChargeAndCycles()
    {
        var section = BatterySection(new SampleSource { Battery = new BatteryInfo([Unit()]) })!;

        Assert.Equal("50.0 Wh", section.Rows.First(r => r.Label == "Original capacity").Value);
        Assert.Equal("42.5 Wh", section.Rows.First(r => r.Label == "Capacity when full today").Value);
        var health = section.Rows.First(r => r.Label == "Battery health");
        Assert.Equal("85% of the original capacity", health.Value);
        Assert.Equal(RowLevel.Good, health.Level);
        Assert.Equal("50%", section.Rows.First(r => r.Label == "Charge level").Value);
        Assert.Equal("On battery", section.Rows.First(r => r.Label == "Power status").Value);
        Assert.Equal("312", section.Rows.First(r => r.Label == "Charge cycles").Value);
    }

    [Theory]
    [InlineData(50_000L, 40_000L, RowLevel.Good)]
    [InlineData(50_000L, 39_000L, RowLevel.Normal)]
    [InlineData(50_000L, 30_000L, RowLevel.Normal)]
    [InlineData(50_000L, 29_000L, RowLevel.Warning)]
    public void Section_HealthLevelFollowsTheThresholds(long design, long full, RowLevel expected)
    {
        var section = BatterySection(new SampleSource { Battery = new BatteryInfo([Unit(design, full)]) })!;

        Assert.Equal(expected, section.Rows.First(r => r.Label == "Battery health").Level);
    }

    [Fact]
    public void Section_LeavesOutWhatTheBatteryDoesNotReport()
    {
        var unit = new BatteryUnit(null, null, null, null, null, null, null, BatteryState.Unknown);

        var section = BatterySection(new SampleSource { Battery = new BatteryInfo([unit]) })!;

        Assert.Equal(["Power status"], section.Rows.Select(r => r.Label));
        Assert.Equal("Not reported", section.Rows[0].Value);
    }

    [Fact]
    public void Section_OnADesktopSaysThereIsNoBattery()
    {
        var section = BatterySection(new SampleSource { Battery = new BatteryInfo([]) })!;

        Assert.Equal("No battery found in this PC", Assert.Single(section.Rows).Value);
    }

    [Fact]
    public void Section_IsLeftOutWhenTheSourceCannotTell()
    {
        Assert.Null(BatterySection(new SampleSource()));
    }

    private sealed class BrokenBattery : IOverviewSource
    {
        private readonly SampleSource _inner = new();

        public ComputerInfo ReadComputer() => _inner.ReadComputer();

        public WindowsInfo ReadWindows() => _inner.ReadWindows();

        public HardwareInfo ReadHardware() => _inner.ReadHardware();

        public MemoryInfo ReadMemory() => _inner.ReadMemory();

        public DiskInfo ReadDisks() => _inner.ReadDisks();

        public IReadOnlyList<StartupItem> ReadStartup() => _inner.ReadStartup();

        public IReadOnlyList<SecurityCheck> ReadSecurity() => _inner.ReadSecurity();

        public BatteryInfo? ReadBattery() => throw new InvalidOperationException("driver unavailable");
    }

    [Fact]
    public void Collect_AFailingBatteryIsReportedAndTheRestStillWorks()
    {
        var overview = OverviewCollector.Collect(new BrokenBattery());

        Assert.Null(overview.Battery);
        Assert.Contains(overview.Problems, p => p.Section == OverviewSection.Battery);
        Assert.NotNull(overview.Computer);
        var section = BatterySection(new BrokenBattery())!;
        Assert.Contains("driver unavailable", section.Rows[0].Value);
    }

    [Fact]
    public void Tile_ShowsHealthChargeAndState()
    {
        var tiles = new DashboardBuilder(English).Build(OverviewCollector.Collect(new SampleSource { Battery = new BatteryInfo([Unit(state: BatteryState.Charging)]) }));

        var tile = Assert.Single(tiles, t => t.Kind == DashboardTileKind.Battery);
        Assert.Equal("Battery health", tile.Title);
        Assert.Equal("85%", tile.Value);
        Assert.Equal("50% charged · Charging", tile.Detail);
        Assert.Equal(RowLevel.Good, tile.Level);
        Assert.Equal(0.85, tile.Fraction);
    }

    [Fact]
    public void Tile_OfAWornBatteryIsAWarning()
    {
        var tiles = new DashboardBuilder(English).Build(OverviewCollector.Collect(new SampleSource { Battery = new BatteryInfo([Unit(50_000, 20_000)]) }));

        Assert.Equal(RowLevel.Warning, tiles.Single(t => t.Kind == DashboardTileKind.Battery).Level);
    }

    [Fact]
    public void Tile_WithoutCapacitiesSaysSo()
    {
        var unit = new BatteryUnit(null, null, null, null, null, null, null, BatteryState.NotCharging);

        var tile = new DashboardBuilder(English).Build(OverviewCollector.Collect(new SampleSource { Battery = new BatteryInfo([unit]) }))
            .Single(t => t.Kind == DashboardTileKind.Battery);

        Assert.Equal("Capacity not reported", tile.Value);
        Assert.Null(tile.Fraction);
        Assert.Equal("Plugged in, not charging", tile.Detail);
    }

    [Fact]
    public void Tile_IsLeftOutOnADesktopAndWhenNotRead()
    {
        var desktop = new DashboardBuilder(English).Build(OverviewCollector.Collect(new SampleSource { Battery = new BatteryInfo([]) }));
        var unknown = new DashboardBuilder(English).Build(OverviewCollector.Collect(new SampleSource()));

        Assert.DoesNotContain(desktop, t => t.Kind == DashboardTileKind.Battery);
        Assert.DoesNotContain(unknown, t => t.Kind == DashboardTileKind.Battery);
    }
}
