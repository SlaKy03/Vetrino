using Vetrino.Core.Cleanup;
using Vetrino.Core.Events;
using Vetrino.Core.Overview;
using Vetrino.Core.Profiles;
using Vetrino.Core.Programs;
using Vetrino.Core.Repairs;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;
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

    /// <summary>Profiles of a typical PC: the signed-in user, another user, an account that no longer exists and a service profile.</summary>
    public static ProfileList Profiles() => new(
    [
        new UserProfile("S-1-5-21-1-2-3-1001", @"PC-ADA\Ada", @"C:\Users\Ada", 48_300_000_000, true, null, true, true, true),
        new UserProfile("S-1-5-21-1-2-3-1002", @"PC-ADA\Marco", @"C:\Users\Marco", 9_700_000_000, false, new DateTime(2026, 11, 28, 18, 42, 0), false, false, true),
        new UserProfile("S-1-5-21-1-2-3-1004", string.Empty, @"C:\Users\old.guest", 1_200_000_000, true, new DateTime(2025, 3, 9, 9, 5, 0), false, false, true),
        new UserProfile("S-1-5-21-1-2-3-1005", @"PC-ADA\Temp", @"C:\Users\Temp", null, true, new DateTime(2026, 2, 1, 8, 0, 0), false, false, false),
        new UserProfile("S-1-5-18", @"NT AUTHORITY\SYSTEM", @"C:\WINDOWS\system32\config\systemprofile", null, true, null, false, false, true),
    ],
    []);

    /// <summary>Installed programs of a typical PC: ordinary ones, a shared runtime, a protected program and one that cannot be removed.</summary>
    public static ProgramList Programs()
    {
        static InstalledProgram Program(string key, string name, string version, string publisher, DateOnly? date, string location, long? size, bool noRemove = false, ProgramScope scope = ProgramScope.Machine) =>
            new(InstalledProgram.MakeId(scope, key), scope, key, name, version, publisher, date, location, size, $@"""{location}\uninstall.exe""", false, noRemove);

        return new ProgramList(
        [
            Program("CloudSync", "CloudSync", "4.2.1", "Example Software", new DateOnly(2026, 11, 3), @"C:\Users\Ada\AppData\Local\Programs\CloudSync", 245_000, scope: ProgramScope.User),
            Program("Notes", "Notes", "2.8", "Example Apps", new DateOnly(2026, 9, 14), @"C:\Program Files\Notes", 58_000),
            Program("MusicPlayer", "Music Player", "1.19.4", "Example Audio", new DateOnly(2026, 6, 30), @"C:\Program Files (x86)\Music Player", 132_000),
            Program("VC", "Microsoft Visual C++ 2015-2022 Redistributable (x64)", "14.40.33810", "Microsoft Corporation", new DateOnly(2026, 5, 2), string.Empty, 20_000),
            Program("Edge", "Microsoft Edge", "142.0.3595.53", "Microsoft Corporation", null, @"C:\Program Files (x86)\Microsoft\Edge\Application", 550_000),
            Program("Vendor", "Vendor Driver Manager", "7.1", "Vendor", new DateOnly(2026, 1, 20), @"C:\Program Files\Vendor", 41_000, noRemove: true),
        ],
        []);
    }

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

    /// <summary>Windows Update as a typical PC shows it: two updates waiting, one failed install with a known code.</summary>
    public static Vetrino.Core.Updates.UpdateSnapshot Updates() => new(
    [
        new("2026-11 Cumulative Update for Windows 11 Version 24H2 for x64-based Systems (KB5099001)", ["5099001"], 640L * 1024 * 1024, "Security Updates", false, true),
        new("Contoso Audio - Sound, media and game controllers driver update", [], 12L * 1024 * 1024, "Drivers", true, false),
    ],
    null,
    [
        new(new DateTimeOffset(2026, 12, 3, 9, 15, 0, TimeSpan.Zero), "2026-11 Cumulative Update for Windows 11 Version 24H2 (KB5099001)", Vetrino.Core.Updates.UpdateOperation.Install, Vetrino.Core.Updates.UpdateResult.Failed, unchecked((int)0x80070422)),
        new(new DateTimeOffset(2026, 11, 12, 18, 40, 0, TimeSpan.Zero), "2026-10 Cumulative Update for Windows 11 Version 24H2 (KB5098000)", Vetrino.Core.Updates.UpdateOperation.Install, Vetrino.Core.Updates.UpdateResult.Succeeded, 0),
        new(new DateTimeOffset(2026, 10, 14, 7, 5, 0, TimeSpan.Zero), "Windows Malicious Software Removal Tool x64 (KB890830)", Vetrino.Core.Updates.UpdateOperation.Install, Vetrino.Core.Updates.UpdateResult.Succeeded, 0),
    ],
    null,
    false);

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
                new ChangeResult(ChangeKind.StopService, "wuauserv", ChangeOutcome.Simulated, null),
                new ChangeResult(ChangeKind.RenameFolder, @"C:\Windows\SoftwareDistribution", ChangeOutcome.Simulated, null),
            ]),
    ];

    public static Vetrino.Core.Printers.PrintersScan Printers() => new(
        [
            new("Office laser", "Generic Laser Driver", "IP_192.168.1.20", true, Vetrino.Core.Printers.PrinterState.Printing,
                [new(1, "Invoice March.pdf", "anna", 2), new(2, "Quarterly report.docx", "marco", 14), new(3, "Contract draft.pdf", "anna", 6)]),
            new("Front desk", "Generic Receipt Driver", "USB001", false, Vetrino.Core.Printers.PrinterState.Ready, []),
            new("Warehouse label printer", "Generic Label Driver", "COM3", false, Vetrino.Core.Printers.PrinterState.Offline, []),
        ],
        new Vetrino.Core.Repairs.Services.ServiceStatus(Vetrino.Core.Repairs.Services.ServiceState.Running, false));

    public static CleanupScan Cleanup() => new(
    [
        new(CleanupArea.UserTemp, 1_288_490_189, 412),
        new(CleanupArea.WindowsTemp, 0, 0, "Administrator rights are needed. Restart Vetrino as administrator."),
        new(CleanupArea.UpdateDownloads, 0, 0, "Administrator rights are needed. Restart Vetrino as administrator."),
        new(CleanupArea.RecycleBin, 3_758_096_384, 1_204),
        new(CleanupArea.OldBackups, 52_428_800, 3),
    ]);

    /// <summary>Vetrino's own backups: a few days of them, the oldest already past the 7 days.</summary>
    public static Vetrino.Core.Safety.Deletion.BackupSummary Backups() =>
        new(@"C:\Users\Ada\AppData\Local\Vetrino\Backups", 1_395_864_371, 9, 52_428_800, 3, 7);

    /// <summary>A finished cleanup of the temporary files and the Recycle Bin.</summary>
    public static RunReport CleanupRun() => new(
        "Cleanup",
        ExecutionMode.Apply,
        [
            new ChangeResult(ChangeKind.DeleteFolder, @"C:\Users\Ada\AppData\Local\Temp\setup-cache-2026", ChangeOutcome.Applied, null),
            new ChangeResult(ChangeKind.DeleteFile, @"C:\Users\Ada\AppData\Local\Temp\report-old.tmp", ChangeOutcome.Applied, null),
            new ChangeResult(ChangeKind.EmptyRecycleBin, "Recycle Bin", ChangeOutcome.Applied, null),
        ]);

    /// <summary>Space the sample cleanup removed: the temporary files and the Recycle Bin of <see cref="Cleanup"/>.</summary>
    public const long CleanupRemoved = 1_288_490_189L + 3_758_096_384L;

    /// <summary>The action log of a few days: a long cleanup with one file in use, a network reset, a startup item and an uninstall.</summary>
    public static IReadOnlyList<ActionLogEntry> Activity()
    {
        var temp = @"C:\Users\Ada\AppData\Local\Temp";
        var backups = @"C:\Users\Ada\AppData\Local\Vetrino\Backups\2026-12-08";
        var cleanup = Now.AddHours(-1);
        var entries = new List<ActionLogEntry>();
        for (var i = 1; i <= 30; i++)
        {
            entries.Add(new(
                cleanup, "cleanup", "Cleanup", ExecutionMode.Apply, ChangeKind.DeleteFile,
                $@"{temp}\installer-cache-{i:D3}\setup-package-{i:D3}.log", ChangeOutcome.Applied,
                $@"Backup saved to {backups}\213015-{i:D3}-setup-package-{i:D3}.log.zip"));
        }

        entries.Add(new(cleanup, "cleanup", "Cleanup", ExecutionMode.Apply, ChangeKind.DeleteFile, $@"{temp}\locked.tmp", ChangeOutcome.Failed, "The file is in use by another process."));
        entries.Add(new(cleanup, "cleanup", "Cleanup", ExecutionMode.Apply, ChangeKind.EmptyRecycleBin, "Recycle Bin", ChangeOutcome.Applied, null));

        var network = Now.AddDays(-1);
        entries.Add(new(network, "network", RepairCatalog.Get(RepairId.Network).Title, ExecutionMode.Apply, ChangeKind.RunCommand, "ipconfig.exe /flushdns", ChangeOutcome.Applied, "Finished with exit code 0."));
        entries.Add(new(network, "network", RepairCatalog.Get(RepairId.Network).Title, ExecutionMode.Apply, ChangeKind.RunCommand, "netsh.exe winsock reset", ChangeOutcome.Applied, "Finished with exit code 0."));

        var startup = Now.AddDays(-2);
        entries.Add(new(startup, "startup", "Turn off Contoso Updater", ExecutionMode.Apply, ChangeKind.DisableStartupItem, "Contoso Updater", ChangeOutcome.Applied, null));

        var programs = Now.AddDays(-3);
        entries.Add(new(programs, "uninstall", "Uninstall Fabrikam Toolbar", ExecutionMode.Simulate, ChangeKind.UninstallProgram, "Fabrikam Toolbar", ChangeOutcome.Simulated, null));

        return [.. entries.OrderBy(e => e.Time)];
    }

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

        // A laptop on a cable and on Wi-Fi, with VMware and the Windows Subsystem for Linux installed.
        public NetworkInfo? ReadNetwork() => new(
        [
            new NetworkAdapterInfo(
                "Ethernet", "Realtek USB GbE Family Controller", "38-22-E2-E9-2B-DC", ["10.0.10.124"], "10.0.10.1", ["8.8.8.8", "1.1.1.1"], true, 1_000_000_000),
            new NetworkAdapterInfo(
                "Wi-Fi", "Intel(R) Wi-Fi 6E AX211", "3C-58-C2-1A-9B-07", ["192.168.1.24"], "192.168.1.1", ["192.168.1.1", "1.1.1.1"], true, 866_700_000),
            new NetworkAdapterInfo(
                "VMware Network Adapter VMnet1", "VMware Virtual Ethernet Adapter for VMnet1", "00-50-56-C0-00-01", ["192.168.182.1"], null, [], true, 100_000_000),
            new NetworkAdapterInfo(
                "VMware Network Adapter VMnet8", "VMware Virtual Ethernet Adapter for VMnet8", "00-50-56-C0-00-08", ["192.168.15.1"], null, [], true, 100_000_000),
            new NetworkAdapterInfo(
                "vEthernet (WSL)", "Hyper-V Virtual Ethernet Adapter", "00-15-5D-4C-21-0A", ["172.24.64.1"], null, [], false, 10_000_000_000),
        ]);

        public BatteryInfo? ReadBattery() => new(
        [
            new BatteryUnit("DELL 9JM71", "SMP", "LION", 54_000, 46_100, 29_900, 214, BatteryState.Discharging),
        ]);

        public bool? ReadRestartPending() => true;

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
