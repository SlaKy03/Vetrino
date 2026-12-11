using System.Globalization;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Tests.Overview;

public class OverviewViewBuilderTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly OverviewViewBuilder Builder = new(English);

    private static IReadOnlyList<ViewSection> BuildFrom(IOverviewSource source) =>
        Builder.Build(OverviewCollector.Collect(source, new FixedClock()));

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SampleSource.Now;
    }

    private static ViewRow Row(IReadOnlyList<ViewSection> sections, int section, string label) =>
        sections[section].Rows.First(r => r.Label == label);

    [Fact]
    public void Build_HasTheSevenSectionsInOrder()
    {
        var sections = BuildFrom(new SampleSource());

        Assert.Equal(["Computer", "Windows", "Hardware", "Memory", "Disks", "Security", "Startup"], sections.Select(s => s.Title));
    }

    [Fact]
    public void Build_ShowsComputerAndWindowsFacts()
    {
        var sections = BuildFrom(new SampleSource());

        Assert.Equal("OFFICE-PC", Row(sections, 0, "Name").Value);
        Assert.Equal("Yes", Row(sections, 0, "Running as administrator").Value);
        Assert.Equal("Windows 11 Pro", Row(sections, 1, "Edition").Value);
        Assert.Equal("26100.1", Row(sections, 1, "Build").Value);
        Assert.Equal("2 d 2 h 5 min", Row(sections, 1, "Running for").Value);
    }

    [Fact]
    public void Build_ShowsMemoryAndHardware()
    {
        var sections = BuildFrom(new SampleSource());

        Assert.Equal("16 GB", Row(sections, 3, "Installed memory").Value);
        Assert.Equal("8 GB", Row(sections, 3, "Available now").Value);
        Assert.Equal("Intel Core i7, 8 cores, 12 threads, 2.8 GHz", Row(sections, 2, "Processor").Value);
        Assert.Equal("Intel UHD (driver 31.0.101)", Row(sections, 2, "Graphics").Value);
    }

    [Fact]
    public void Build_HealthyDiskIsGood_AndRoomyVolumeIsNormal()
    {
        var sections = BuildFrom(new SampleSource());

        var disk = Row(sections, 4, "Disk 0");
        Assert.Equal(RowLevel.Good, disk.Level);
        Assert.Equal("Samsung SSD 980, 512 GB, SSD, NVMe, healthy", disk.Value);

        var volume = Row(sections, 4, @"C:\ (System)");
        Assert.Equal(RowLevel.Normal, volume.Level);
        Assert.Equal("NTFS, 200 GB free of 500 GB", volume.Value);
    }

    [Fact]
    public void Build_VolumeWithLessThanTenPercentFree_IsAWarning()
    {
        var source = new SampleSource { Volumes = [new Volume(@"D:\", null, "NTFS", 1000, 99)] };

        var volume = Row(BuildFrom(source), 4, @"D:\");

        Assert.Equal(RowLevel.Warning, volume.Level);
    }

    [Fact]
    public void Build_VolumeWithExactlyTenPercentFree_IsNotAWarning()
    {
        var source = new SampleSource { Volumes = [new Volume(@"D:\", null, "NTFS", 1000, 100)] };

        Assert.Equal(RowLevel.Normal, Row(BuildFrom(source), 4, @"D:\").Level);
    }

    [Fact]
    public void Build_SecurityStatusesMapToLevelsAndMessages()
    {
        var source = new SampleSource
        {
            Security =
            [
                new SecurityCheck(SecurityCheckKind.Antivirus, SecurityStatus.Ok, "Windows Defender"),
                new SecurityCheck(SecurityCheckKind.Firewall, SecurityStatus.Warning, "Public"),
                new SecurityCheck(SecurityCheckKind.Tpm, SecurityStatus.Unknown, null),
            ],
        };

        var sections = BuildFrom(source);

        var antivirus = Row(sections, 6, "Antivirus");
        Assert.Equal(RowLevel.Good, antivirus.Level);
        Assert.Equal("Active and up to date (Windows Defender)", antivirus.Value);

        var firewall = Row(sections, 6, "Firewall");
        Assert.Equal(RowLevel.Warning, firewall.Level);
        Assert.Equal("Off for some network types (Public)", firewall.Value);

        Assert.Equal(RowLevel.Normal, Row(sections, 6, "TPM").Level);
    }

    [Fact]
    public void Build_StartupItemsAreListed_AndDisabledOnesAreMarked()
    {
        var overview = OverviewCollector.Collect(new SampleSource()) with
        {
            Startup =
            [
                new StartupItem("Teams", "teams.exe", "HKCU", StartupScope.User, true),
                new StartupItem("Updater", "up.exe", "HKLM", StartupScope.Machine, false),
            ],
        };

        var rows = Builder.Build(overview)[5].Rows;

        Assert.Equal("teams.exe", rows.First(r => r.Label == "Teams").Value);
        Assert.Equal("up.exe (disabled)", rows.First(r => r.Label == "Updater").Value);
    }

    [Fact]
    public void Build_NoStartupItems_SaysNone()
    {
        var overview = OverviewCollector.Collect(new SampleSource()) with { Startup = [] };

        Assert.Equal("None", Builder.Build(overview)[5].Rows.Single().Value);
    }

    [Fact]
    public void Build_UnreadSection_ShowsAWarningWithTheReason()
    {
        var sections = BuildFrom(new FailingSource());

        var windows = sections[1].Rows.Single();
        Assert.Equal("Not available", windows.Label);
        Assert.Equal("This information could not be read: registry unavailable", windows.Value);
        Assert.Equal(RowLevel.Warning, windows.Level);
        Assert.Equal("Windows", sections[1].Title);
    }

    [Fact]
    public void Build_SecurityKindsAllHaveNames()
    {
        foreach (var kind in Enum.GetValues<SecurityCheckKind>())
        {
            Assert.False(string.IsNullOrWhiteSpace(Vetrino.Core.Localization.Text.Get(OverviewViewBuilder.SecurityNameKey(kind), English)));
        }
    }

    [Fact]
    public void Build_NetworkSection_ListsTheAdapterWithoutIpv6()
    {
        var adapter = new NetworkAdapterInfo(
            "Wi-Fi", "Intel AX211", "AA-BB-CC-DD-EE-FF", ["192.168.1.20"], "192.168.1.1", ["192.168.1.1", "8.8.8.8"], true, 866_000_000);
        var sections = BuildFrom(new SampleSource { Network = new NetworkInfo([adapter]) });

        // Network comes right after Windows, before the hardware; Startup is last.
        Assert.Equal(["Computer", "Windows", "Network"], sections.Take(3).Select(s => s.Title));
        Assert.Equal("Startup", sections[^1].Title);
        var network = sections[2];
        Assert.Equal("Network", network.Title);
        Assert.Equal("Wi-Fi (Intel AX211)", network.Rows.Single(r => r.Label == "Adapter").Value);
        Assert.Equal("192.168.1.20", network.Rows.Single(r => r.Label == "IPv4 address").Value);
        Assert.Equal("192.168.1.1", network.Rows.Single(r => r.Label == "Default gateway").Value);
        Assert.Equal("192.168.1.1, 8.8.8.8", network.Rows.Single(r => r.Label == "DNS servers").Value);
        Assert.Equal("AA-BB-CC-DD-EE-FF", network.Rows.Single(r => r.Label == "MAC address").Value);
        Assert.Equal("Yes", network.Rows.Single(r => r.Label == "Address from DHCP").Value);
        Assert.Equal("866 Mbit/s", network.Rows.Single(r => r.Label == "Link speed").Value);
        Assert.DoesNotContain(network.Rows, r => r.Label.Contains("IPv6", StringComparison.Ordinal));
    }

    [Fact]
    public void Build_WithoutNetworkData_LeavesTheNetworkSectionOut()
    {
        Assert.DoesNotContain(BuildFrom(new SampleSource()), s => s.Title == "Network");
    }

    [Fact]
    public void Build_NoConnectedAdapter_SaysSo()
    {
        var network = BuildFrom(new SampleSource { Network = new NetworkInfo([]) }).Single(s => s.Title == "Network");

        Assert.Equal("No connected adapter has an IPv4 address.", Assert.Single(network.Rows).Value);
    }

    [Theory]
    [InlineData(true, "Yes", RowLevel.Warning)]
    [InlineData(false, "No", RowLevel.Normal)]
    public void Build_WindowsSection_ShowsARestartPending(bool pending, string value, RowLevel level)
    {
        var row = Row(BuildFrom(new SampleSource { RestartPending = pending }), 1, "Restart pending");

        Assert.Equal(value, row.Value);
        Assert.Equal(level, row.Level);
    }

    [Fact]
    public void Build_WithoutRestartData_HasNoRestartRow()
    {
        Assert.DoesNotContain(BuildFrom(new SampleSource())[1].Rows, r => r.Label == "Restart pending");
    }
}
