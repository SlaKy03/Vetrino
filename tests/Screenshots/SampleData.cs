using Vetrino.Core.Events;
using Vetrino.Core.Overview;
using Vetrino.Core.Repairs;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety;
using Vetrino.Core.Startup;

namespace Vetrino.Screenshots;

/// <summary>Made-up PC and event data. Nothing here is read from the machine that runs the screenshots.</summary>
internal static class SampleData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 8, 22, 30, 0, TimeSpan.Zero);

    public static PcOverview Overview() =>
        OverviewCollector.Collect(new SampleSource(), new FixedTime(Now));

    public static readonly string[] RepairOutput =
    [
        "Windows IP Configuration",
        "Successfully flushed the DNS Resolver Cache.",
        "Successfully reset the Winsock Catalog.",
        "You must restart the computer in order to complete the reset.",
    ];

    private const string UserRun = @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string MachineRun = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>Startup programs and tasks of a typical PC: one protected, one off, one updater, one task off.</summary>
    public static StartupList Startup() => new(
    [
        new("run:HKCU:CloudSync", StartupKind.RunKey, "CloudSync", @"""C:\Users\Ada\AppData\Local\CloudSync\CloudSync.exe"" /background", UserRun, false, true, "CloudSync"),
        new("run:HKLM:SecurityHealth", StartupKind.RunKey, "SecurityHealth", @"C:\Windows\system32\SecurityHealthSystray.exe", MachineRun, true, true, "SecurityHealth"),
        new("run:HKLM:AudioService", StartupKind.RunKey, "AudioService", @"""C:\Program Files\Audio\AudioService64.exe"" -background", MachineRun, true, true, "AudioService"),
        new("run:HKCU:MusicPlayer", StartupKind.RunKey, "MusicPlayer", @"""C:\Users\Ada\AppData\Roaming\MusicPlayer\MusicPlayer.exe"" --minimized", UserRun, false, false, "MusicPlayer"),
        new("folder:HKCU:Notes.lnk", StartupKind.StartupFolder, "Notes", @"C:\Users\Ada\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup\Notes.lnk", @"C:\Users\Ada\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup", false, true, "Notes.lnk"),
        new(@"task:\BrowserUpdateTaskMachine", StartupKind.ScheduledTask, "BrowserUpdateTaskMachine", @"C:\Program Files (x86)\Browser\Update\BrowserUpdate.exe /ua /installsource scheduler", Text.Format(TextKeys.StartupLocationTask, @"\"), true, true, @"\BrowserUpdateTaskMachine"),
        new(@"task:\Vendor\Nightly backup", StartupKind.ScheduledTask, "Nightly backup", @"C:\Program Files\Backup\backup.exe --quiet", Text.Format(TextKeys.StartupLocationTask, @"\Vendor"), true, false, @"\Vendor\Nightly backup"),
    ],
    []);

    /// <summary>A finished network reset and a simulated cleanup, as the repairs page would show them.</summary>
    public static IReadOnlyList<RunReport> Repairs() =>
    [
        new(
            RepairCatalog.Get(RepairId.Network).Title,
            ExecutionMode.Apply,
            [
                new ChangeResult(ChangeKind.RunCommand, "ipconfig.exe /flushdns", ChangeOutcome.Applied, "Finished with exit code 0. Successfully flushed the DNS Resolver Cache."),
                new ChangeResult(ChangeKind.RunCommand, "netsh.exe winsock reset", ChangeOutcome.Applied, "Finished with exit code 0. You must restart the computer in order to complete the reset."),
                new ChangeResult(ChangeKind.RunCommand, "netsh.exe int ip reset", ChangeOutcome.Failed, "The command ended with exit code 1. Access is denied."),
            ]),
        new(
            RepairCatalog.Get(RepairId.WindowsUpdate).Title,
            ExecutionMode.Simulate,
            [
                new ChangeResult(ChangeKind.RunCommand, "net.exe stop wuauserv /y", ChangeOutcome.Simulated, null),
                new ChangeResult(ChangeKind.RenameFolder, @"C:\Windows\SoftwareDistribution", ChangeOutcome.Simulated, null),
            ]),
    ];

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
