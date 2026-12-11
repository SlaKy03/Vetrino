namespace Vetrino.Core.Overview;

/// <summary>
/// Where the overview reads its data from. The real one reads Windows; tests
/// use a fake. Every method only reads: nothing here changes the PC.
/// </summary>
public interface IOverviewSource
{
    ComputerInfo ReadComputer();

    WindowsInfo ReadWindows();

    HardwareInfo ReadHardware();

    MemoryInfo ReadMemory();

    DiskInfo ReadDisks();

    IReadOnlyList<StartupItem> ReadStartup();

    IReadOnlyList<SecurityCheck> ReadSecurity();

    /// <summary>The connected network adapters. A source that cannot tell leaves the section out.</summary>
    NetworkInfo? ReadNetwork() => null;

    /// <summary>The batteries; an empty list on a PC without one. A source that cannot tell leaves the section out.</summary>
    BatteryInfo? ReadBattery() => null;

    /// <summary>Whether Windows waits for a restart. <c>null</c> when the source cannot tell.</summary>
    bool? ReadRestartPending() => null;
}
