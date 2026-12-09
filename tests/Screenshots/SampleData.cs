using Vetrino.Core.Events;
using Vetrino.Core.Overview;

namespace Vetrino.Screenshots;

/// <summary>Made-up PC and event data. Nothing here is read from the machine that runs the screenshots.</summary>
internal static class SampleData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 8, 22, 30, 0, TimeSpan.Zero);

    public static PcOverview Overview() =>
        OverviewCollector.Collect(new SampleSource(), new FixedTime(Now));

    public static EventDiagnosis Events() => EventAnalyzer.Analyze(EventReadResult(), Now, 30);

    private static EventReadResult EventReadResult()
    {
        LogEvent At(string provider, int id, double daysAgo, string? message = null, EventSeverity severity = EventSeverity.Error) =>
            new(Now.AddDays(-daysAgo), "System", provider, id, severity, message);

        var events = new List<LogEvent>
        {
            At(
                "Microsoft-Windows-WER-SystemErrorReporting",
                1001,
                3,
                "The computer has rebooted from a bugcheck.  The bugcheck was: 0x0000000a (0x0000000000000010, 0x0000000000000002, 0x0000000000000000, 0xfffff80012345678)."),
            At("Microsoft-Windows-Kernel-Power", 41, 3, null, EventSeverity.Critical),
            At("Microsoft-Windows-Kernel-Power", 41, 12, null, EventSeverity.Critical),
            At("disk", 7, 5),
            At("disk", 153, 5, null, EventSeverity.Warning),
        };

        for (var i = 0; i < 6; i++)
        {
            events.Add(At("Service Control Manager", 7034, 1 + i * 3, "The Sample Service terminated unexpectedly."));
        }

        for (var i = 0; i < 4; i++)
        {
            events.Add(At("Application Error", 1000, 2 + i * 5, "Faulting application name: sample.exe"));
        }

        return new EventReadResult(events, false, []);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class SampleSource : IOverviewSource
    {
        private const long Gb = 1024L * 1024 * 1024;

        public ComputerInfo ReadComputer() =>
            new("OFFICE-PC", @"OFFICE\anna", false, "Dell Inc.", "Latitude 5540", "ABC123", "WORKGROUP");

        public WindowsInfo ReadWindows() =>
            new("Windows 11 Pro", "24H2", "26100.1", "X64", Now.AddYears(-1), Now.AddDays(-21));

        public HardwareInfo ReadHardware() => new(
            [new ProcessorInfo("Intel Core i7-1355U", 10, 12, 1700)],
            "1.14.0",
            new DateTimeOffset(2024, 3, 1, 0, 0, 0, TimeSpan.Zero),
            "Dell Inc.",
            "0ABC12",
            [new GraphicsInfo("Intel Iris Xe Graphics", "31.0.101.5186")]);

        public MemoryInfo ReadMemory() => new(
            16 * Gb,
            2 * Gb,
            [
                new MemoryModule("DIMM A", 8 * Gb, 5200, "Samsung"),
                new MemoryModule("DIMM B", 8 * Gb, 5200, "Samsung"),
            ]);

        public DiskInfo ReadDisks() => new(
            [new PhysicalDisk(0, "Samsung SSD 980 512GB", 512 * Gb, "SSD", "NVMe", DiskHealth.Healthy)],
            [
                new Volume(@"C:\", "System", "NTFS", 475 * Gb, 24 * Gb),
                new Volume(@"D:\", "Data", "NTFS", 1024 * Gb, 700 * Gb),
            ]);

        public IReadOnlyList<StartupItem> ReadStartup() =>
        [
            new StartupItem("Sample Chat", @"C:\Apps\Chat\chat.exe --background", @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run", StartupScope.User, true),
            new StartupItem("Sample Updater", @"C:\Apps\Updater\updater.exe", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run", StartupScope.Machine, true),
        ];

        public IReadOnlyList<SecurityCheck> ReadSecurity() =>
        [
            new SecurityCheck(SecurityCheckKind.Antivirus, SecurityStatus.Ok, "Windows Defender"),
            new SecurityCheck(SecurityCheckKind.Firewall, SecurityStatus.Warning, null),
            new SecurityCheck(SecurityCheckKind.SecureBoot, SecurityStatus.Ok, null),
            new SecurityCheck(SecurityCheckKind.Tpm, SecurityStatus.Ok, "2.0"),
            new SecurityCheck(SecurityCheckKind.BitLocker, SecurityStatus.Warning, null),
        ];
    }
}
