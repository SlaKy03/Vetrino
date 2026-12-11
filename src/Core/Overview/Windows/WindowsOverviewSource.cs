using System.Runtime.Versioning;

namespace Vetrino.Core.Overview.Windows;

/// <summary>Reads the overview from the running Windows. Read-only.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsOverviewSource : IOverviewSource
{
    public ComputerInfo ReadComputer() => SystemInfoReader.ReadComputer();

    public WindowsInfo ReadWindows() => SystemInfoReader.ReadWindows();

    public HardwareInfo ReadHardware() => HardwareReader.ReadHardware();

    public MemoryInfo ReadMemory() => HardwareReader.ReadMemory();

    public DiskInfo ReadDisks() => HardwareReader.ReadDisks();

    public IReadOnlyList<StartupItem> ReadStartup() => StartupReader.Read();

    public IReadOnlyList<SecurityCheck> ReadSecurity() => SecurityReader.Read();

    public NetworkInfo? ReadNetwork() => NetworkReader.Read();

    public BatteryInfo? ReadBattery() => BatteryReader.Read();

    public bool? ReadRestartPending() => RestartPendingReader.Read();
}
