namespace Vetrino.Core.Overview;

/// <summary>The sections of the PC overview.</summary>
public enum OverviewSection
{
    Computer,
    Windows,
    Hardware,
    Memory,
    Disks,
    Startup,
    Security,
    Network,
    Battery,
}

/// <summary>A section that could not be read, and why.</summary>
public sealed record SectionProblem(OverviewSection Section, string Message);

/// <summary>
/// Everything the overview found about this PC. A section is <c>null</c> when it
/// could not be read; the reason is in <see cref="Problems"/>.
/// </summary>
public sealed record PcOverview(
    DateTimeOffset CollectedAt,
    ComputerInfo? Computer,
    WindowsInfo? Windows,
    HardwareInfo? Hardware,
    MemoryInfo? Memory,
    DiskInfo? Disks,
    IReadOnlyList<StartupItem>? Startup,
    IReadOnlyList<SecurityCheck>? Security,
    IReadOnlyList<SectionProblem> Problems,
    NetworkInfo? Network = null,
    bool? RestartPending = null,
    BatteryInfo? Battery = null);
