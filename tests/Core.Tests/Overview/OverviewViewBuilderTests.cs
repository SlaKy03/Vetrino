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

        Assert.Equal(["Computer", "Windows", "Hardware", "Memory", "Disks", "Startup", "Security"], sections.Select(s => s.Title));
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
}
