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
}
