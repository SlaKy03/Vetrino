using Vetrino.Core.Overview;

namespace Vetrino.Core.Tests.Overview;

/// <summary>A complete, healthy overview used by the tests, and a source that returns it.</summary>
internal sealed class SampleSource : IOverviewSource
{
    public static readonly DateTimeOffset Now = new(2026, 12, 8, 22, 30, 0, TimeSpan.Zero);

    public string ComputerName { get; init; } = "OFFICE-PC";

    public IReadOnlyList<Volume> Volumes { get; init; } =
        [new Volume(@"C:\", "System", "NTFS", 500L * 1024 * 1024 * 1024, 200L * 1024 * 1024 * 1024)];

    public IReadOnlyList<SecurityCheck> Security { get; init; } =
    [
        new SecurityCheck(SecurityCheckKind.Antivirus, SecurityStatus.Ok, "Windows Defender"),
        new SecurityCheck(SecurityCheckKind.Firewall, SecurityStatus.Ok, null),
    ];

    public Func<ComputerInfo>? ComputerOverride { get; init; }

    /// <summary>Left empty, a source that cannot read the network: the section and the tiles are then left out.</summary>
    public NetworkInfo? Network { get; init; }

    public bool? RestartPending { get; init; }

    /// <summary>Left empty, a source that cannot read the battery: the section and the tile are then left out.</summary>
    public BatteryInfo? Battery { get; init; }

    public ComputerInfo ReadComputer() =>
        ComputerOverride?.Invoke() ?? new ComputerInfo(ComputerName, @"OFFICE\anna", true, "Dell Inc.", "Latitude 5540", "ABC123", "WORKGROUP");

    public WindowsInfo ReadWindows() =>
        new("Windows 11 Pro", "24H2", "26100.1", "X64", Now.AddYears(-1), Now.AddHours(-50).AddMinutes(-5));

    public HardwareInfo ReadHardware() => new(
        [new ProcessorInfo("Intel Core i7", 8, 12, 2800)],
        "1.2.3",
        new DateTimeOffset(2024, 3, 1, 0, 0, 0, TimeSpan.Zero),
        "Dell Inc.",
        "0ABC",
        [new GraphicsInfo("Intel UHD", "31.0.101")]);

    public MemoryInfo ReadMemory() => new(
        16L * 1024 * 1024 * 1024,
        8L * 1024 * 1024 * 1024,
        [new MemoryModule("DIMM A", 8L * 1024 * 1024 * 1024, 3200, "Samsung")]);

    public DiskInfo ReadDisks() => new(
        [new PhysicalDisk(0, "Samsung SSD 980", 512L * 1024 * 1024 * 1024, "SSD", "NVMe", DiskHealth.Healthy)],
        Volumes);

    public IReadOnlyList<StartupItem> ReadStartup() =>
        [new StartupItem("Teams", @"C:\Teams\Teams.exe --background", @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run", StartupScope.User, true)];

    public IReadOnlyList<SecurityCheck> ReadSecurity() => Security;

    public NetworkInfo? ReadNetwork() => Network;

    public BatteryInfo? ReadBattery() => Battery;

    public bool? ReadRestartPending() => RestartPending;
}

/// <summary>A source where chosen sections fail.</summary>
internal sealed class FailingSource : IOverviewSource
{
    private readonly SampleSource _inner = new();

    public ComputerInfo ReadComputer() => _inner.ReadComputer();

    public WindowsInfo ReadWindows() => throw new InvalidOperationException("registry unavailable");

    public HardwareInfo ReadHardware() => _inner.ReadHardware();

    public MemoryInfo ReadMemory() => _inner.ReadMemory();

    public DiskInfo ReadDisks() => throw new UnauthorizedAccessException("access denied");

    public IReadOnlyList<StartupItem> ReadStartup() => _inner.ReadStartup();

    public IReadOnlyList<SecurityCheck> ReadSecurity() => _inner.ReadSecurity();
}
