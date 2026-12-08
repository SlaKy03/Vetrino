using Vetrino.Core.Overview;

namespace Vetrino.Cli.Tests;

/// <summary>A small, healthy PC for the command tests.</summary>
internal sealed class FakeOverviewSource : IOverviewSource
{
    public ComputerInfo ReadComputer() => new("TEST-PC", @"TEST\anna", false, "Acme", "Box 1", null, "WORKGROUP");

    public WindowsInfo ReadWindows() => new("Windows 11 Pro", "24H2", "26100.1", "X64", null, DateTimeOffset.Now.AddHours(-3));

    public HardwareInfo ReadHardware() => new([new ProcessorInfo("Test CPU", 4, 8, 3000)], null, null, null, null, []);

    public MemoryInfo ReadMemory() => new(8L << 30, 4L << 30, []);

    public DiskInfo ReadDisks() => new([], [new Volume(@"C:\", null, "NTFS", 1000, 50)]);

    public IReadOnlyList<StartupItem> ReadStartup() => [];

    public IReadOnlyList<SecurityCheck> ReadSecurity() =>
        [new SecurityCheck(SecurityCheckKind.Firewall, SecurityStatus.Ok, null)];
}
