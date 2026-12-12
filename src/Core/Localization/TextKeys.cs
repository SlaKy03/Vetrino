namespace Vetrino.Core.Localization;

/// <summary>
/// Stable keys of every user-facing string. A key never changes when its
/// English text changes, so translations do not break.
/// </summary>
public static partial class TextKeys
{
    public const string AppTagline = "App.Tagline";

    public const string MainWindowTitle = "MainWindow.Title";
    public const string MainWindowWelcome = "MainWindow.Welcome";

    public const string OverviewTitle = "Overview.Title";
    public const string OverviewIntro = "Overview.Intro";
    public const string OverviewComputer = "Overview.Section.Computer";
    public const string OverviewWindows = "Overview.Section.Windows";
    public const string OverviewHardware = "Overview.Section.Hardware";
    public const string OverviewMemory = "Overview.Section.Memory";
    public const string OverviewDisks = "Overview.Section.Disks";
    public const string OverviewStartup = "Overview.Section.Startup";
    public const string OverviewSecurity = "Overview.Section.Security";
    public const string OverviewNotAvailable = "Overview.NotAvailable";
    public const string OverviewNotRead = "Overview.NotRead";
    public const string OverviewNotReadBecause = "Overview.NotReadBecause";
    public const string OverviewYes = "Overview.Yes";
    public const string OverviewNo = "Overview.No";
    public const string OverviewNone = "Overview.None";
    public const string OverviewName = "Overview.Label.Name";
    public const string OverviewUser = "Overview.Label.User";
    public const string OverviewAdministrator = "Overview.Label.Administrator";
    public const string OverviewDomain = "Overview.Label.Domain";
    public const string OverviewManufacturer = "Overview.Label.Manufacturer";
    public const string OverviewModel = "Overview.Label.Model";
    public const string OverviewSerialNumber = "Overview.Label.SerialNumber";
    public const string OverviewEdition = "Overview.Label.Edition";
    public const string OverviewVersion = "Overview.Label.Version";
    public const string OverviewBuild = "Overview.Label.Build";
    public const string OverviewArchitecture = "Overview.Label.Architecture";
    public const string OverviewInstalled = "Overview.Label.Installed";
    public const string OverviewLastBoot = "Overview.Label.LastBoot";
    public const string OverviewUptime = "Overview.Label.Uptime";
    public const string OverviewUptimeFormat = "Overview.Uptime.Format";
    public const string OverviewProcessor = "Overview.Label.Processor";
    public const string OverviewProcessorDetail = "Overview.Processor.Detail";
    public const string OverviewMotherboard = "Overview.Label.Motherboard";
    public const string OverviewBios = "Overview.Label.Bios";
    public const string OverviewGraphics = "Overview.Label.Graphics";
    public const string OverviewDriver = "Overview.Driver";
    public const string OverviewInstalledMemory = "Overview.Label.InstalledMemory";
    public const string OverviewAvailableMemory = "Overview.Label.AvailableMemory";
    public const string OverviewModule = "Overview.Label.Module";
    public const string OverviewModuleSlot = "Overview.Label.ModuleSlot";
    public const string OverviewDisk = "Overview.Label.Disk";
    public const string OverviewVolumeDetail = "Overview.Volume.Detail";
    public const string OverviewHealthHealthy = "Overview.Health.Healthy";
    public const string OverviewHealthWarning = "Overview.Health.Warning";
    public const string OverviewHealthUnhealthy = "Overview.Health.Unhealthy";
    public const string OverviewHealthUnknown = "Overview.Health.Unknown";
    public const string OverviewStartupItems = "Overview.Label.StartupItems";
    public const string OverviewStartupDisabled = "Overview.Startup.Disabled";
    public const string SecurityAntivirus = "Security.Antivirus";
    public const string SecurityFirewall = "Security.Firewall";
    public const string SecurityUac = "Security.Uac";
    public const string SecuritySecureBoot = "Security.SecureBoot";
    public const string SecurityTpm = "Security.Tpm";
    public const string SecurityBitLocker = "Security.BitLocker";
    public const string SecurityAntivirusOk = "Security.Antivirus.Ok";
    public const string SecurityAntivirusWarning = "Security.Antivirus.Warning";
    public const string SecurityFirewallOk = "Security.Firewall.Ok";
    public const string SecurityFirewallWarning = "Security.Firewall.Warning";
    public const string SecurityUacOk = "Security.Uac.Ok";
    public const string SecurityUacWarning = "Security.Uac.Warning";
    public const string SecuritySecureBootOk = "Security.SecureBoot.Ok";
    public const string SecuritySecureBootWarning = "Security.SecureBoot.Warning";
    public const string SecurityTpmOk = "Security.Tpm.Ok";
    public const string SecurityTpmWarning = "Security.Tpm.Warning";
    public const string SecurityBitLockerOk = "Security.BitLocker.Ok";
    public const string SecurityBitLockerWarning = "Security.BitLocker.Warning";
    public const string SecurityUnknown = "Security.Unknown";
    public const string ReportTitle = "Report.Title";
    public const string ReportGenerated = "Report.Generated";
    public const string ReportAttention = "Report.Attention";
    public const string ReportNothingToCheck = "Report.NothingToCheck";
    public const string ReportFooter = "Report.Footer";
    public const string ReportFileSaved = "Report.FileSaved";
    public const string OverviewScan = "Overview.Scan";
    public const string OverviewScanning = "Overview.Scanning";
    public const string OverviewSaveReport = "Overview.SaveReport";
    public const string OverviewReportFileFilter = "Overview.ReportFileFilter";
    public const string OverviewSaveFailed = "Overview.SaveFailed";
    public const string OverviewScanFailed = "Overview.ScanFailed";
    public const string OverviewDone = "Overview.Done";
    public const string NavOverview = "Nav.Overview";
    public const string NavEvents = "Nav.Events";
    public const string StateErrorTitle = "State.ErrorTitle";
    public const string StateRetry = "State.Retry";
    public const string OverviewEmpty = "Overview.Empty";
    public const string OverviewQuickActions = "Overview.QuickActions";
    public const string OverviewQuickActionsHint = "Overview.QuickActionsHint";
    public const string EventsTitle = "Events.Title";
    public const string EventsIntro = "Events.Intro";
    public const string EventsScan = "Events.Scan";
    public const string EventsPeriodChoice = "Events.PeriodChoice";
    public const string EventsDaysChoice = "Events.DaysChoice";
    public const string EventsTileNone = "Events.Tile.None";
    public const string EventsTileTimes = "Events.Tile.Times";
    public const string EventsTileLast = "Events.Tile.Last";
    public const string EventsTableRecurring = "Events.Table.Recurring";
    public const string EventsTableRecurringText = "Events.Table.RecurringText";
    public const string EventsColKind = "Events.Col.Kind";
    public const string EventsColDetail = "Events.Col.Detail";
    public const string EventsColCount = "Events.Col.Count";
    public const string EventsColLast = "Events.Col.Last";
    public const string EventsColCause = "Events.Col.Cause";
    public const string EventsFilterHint = "Events.FilterHint";
    public const string EventsSelectRow = "Events.SelectRow";
    public const string EventsTableTitle = "Events.Table.Title";
    public const string EventsEmpty = "Events.Empty";
    public const string EventsScanning = "Events.Scanning";
    public const string EventsDone = "Events.Done";
    public const string EventsScanFailed = "Events.ScanFailed";
    public const string StateWorking = "State.Working";
    public const string ReportStatusGood = "Report.Status.Good";
    public const string ReportStatusWarning = "Report.Status.Warning";
    public const string ThemeLabel = "Theme.Label";
    public const string ThemeSystem = "Theme.System";
    public const string ThemeLight = "Theme.Light";
    public const string ThemeDark = "Theme.Dark";
    public const string CliExamining = "Cli.Examining";
    public const string CliNotWindows = "Cli.NotWindows";
    public const string CliUnknownOption = "Cli.UnknownOption";
    public const string CliReportNeedsFile = "Cli.Report.NeedsFile";
    public const string CliReportExists = "Cli.Report.Exists";
    public const string CliReportFailed = "Cli.Report.Failed";

    public const string CliUsage = "Cli.Usage";
    public const string CliUnknownCommand = "Cli.UnknownCommand";
    public const string SafetyReasonInvalidPath = "Safety.Reason.InvalidPath";
    public const string SafetyReasonShortName = "Safety.Reason.ShortName";
    public const string SafetyReasonInvalidKey = "Safety.Reason.InvalidKey";
    public const string SafetyReasonProtected = "Safety.Reason.Protected";
    public const string SafetyReasonContainsProtected = "Safety.Reason.ContainsProtected";
    public const string SafetyReasonInsideProtected = "Safety.Reason.InsideProtected";
    public const string SafetyReasonNotFound = "Safety.Reason.NotFound";
    public const string SafetyReasonCheckFailed = "Safety.Reason.CheckFailed";
    public const string SafetyReasonEarlierStepFailed = "Safety.Reason.EarlierStepFailed";
    public const string SafetyReasonChangedSinceBackup = "Safety.Reason.ChangedSinceBackup";
    public const string SafetyReasonMovedSinceBackup = "Safety.Reason.MovedSinceBackup";
    public const string SafetyReasonThroughLink = "Safety.Reason.ThroughLink";
    public const string SafetyReasonNetworkDrive = "Safety.Reason.NetworkDrive";
    public const string SafetyKindStopService = "Safety.Kind.StopService";
    public const string SafetyKindStartService = "Safety.Kind.StartService";
    public const string RepairServiceMissing = "Repair.Service.Missing";
    public const string RepairServiceDisabled = "Repair.Service.Disabled";
    public const string RepairServiceAlreadyStopped = "Repair.Service.AlreadyStopped";
    public const string RepairServiceAlreadyRunning = "Repair.Service.AlreadyRunning";
    public const string RepairServiceStopped = "Repair.Service.Stopped";
    public const string RepairServiceStarted = "Repair.Service.Started";
    public const string RepairServiceStopTimeout = "Repair.Service.StopTimeout";
    public const string RepairServiceStartTimeout = "Repair.Service.StartTimeout";
    public const string RepairServiceRefused = "Repair.Service.Refused";
    public const string RepairCommandRestartNeeded = "Repair.Command.RestartNeeded";
    public const string SafetyKindDeleteFile = "Safety.Kind.DeleteFile";
    public const string SafetyKindDeleteFolder = "Safety.Kind.DeleteFolder";
    public const string SafetyKindDeleteRegistryKey = "Safety.Kind.DeleteRegistryKey";
    public const string SafetyOutcomeSimulated = "Safety.Outcome.Simulated";
    public const string SafetyOutcomeApplied = "Safety.Outcome.Applied";
    public const string SafetyOutcomeBlocked = "Safety.Outcome.Blocked";
    public const string SafetyOutcomeNotFound = "Safety.Outcome.NotFound";
    public const string SafetyOutcomeCancelled = "Safety.Outcome.Cancelled";
    public const string SafetyOutcomeFailed = "Safety.Outcome.Failed";
    public const string SafetyDetailBackup = "Safety.Detail.Backup";
    public const string SafetyKindRestoreBackup = "Safety.Kind.RestoreBackup";
    public const string RestoreReasonNoBackup = "Restore.Reason.NoBackup";
    public const string RestoreReasonExists = "Restore.Reason.Exists";
    public const string RestoreReasonBadEntry = "Restore.Reason.BadEntry";
    public const string RestoreDetailDone = "Restore.Detail.Done";
    public const string RestoreDetailLinks = "Restore.Detail.Links";
    public const string SafetyDetailLinkOnly = "Safety.Detail.LinkOnly";
    public const string SafetyConfirmChanges = "Safety.Confirm.Changes";
    public const string SafetyConfirmSkipped = "Safety.Confirm.Skipped";
    public const string SafetyConfirmQuestion = "Safety.Confirm.Question";
    public const string SafetyConfirmAnswer = "Safety.Confirm.Answer";
    public const string CliDeleteTitle = "Cli.Delete.Title";
    public const string CliRestoreTitle = "Cli.Restore.Title";
    public const string CliRestoreNone = "Cli.Restore.None";
    public const string CliRestoreHeader = "Cli.Restore.Header";
    public const string CliRestoreHint = "Cli.Restore.Hint";
    public const string CliRestoreBadNumber = "Cli.Restore.BadNumber";
    public const string CliRestoreBackupGone = "Cli.Restore.BackupGone";
    public const string CliDeleteMissingTarget = "Cli.Delete.MissingTarget";
    public const string CliSimulationNotice = "Cli.SimulationNotice";
    public const string CliCancelled = "Cli.Cancelled";
    public const string CliSummary = "Cli.Summary";
    public const string CliLogLocation = "Cli.LogLocation";

    public const string EventsSectionDiagnosis = "Events.Section.Diagnosis";
    public const string EventsSectionRecurring = "Events.Section.Recurring";
    public const string EventsPeriod = "Events.Label.Period";
    public const string EventsPeriodValue = "Events.Period.Value";
    public const string EventsNoProblemsLabel = "Events.NoProblems.Label";
    public const string EventsNoProblemsValue = "Events.NoProblems.Value";
    public const string EventsNoteLabel = "Events.Label.Note";
    public const string EventsTruncated = "Events.Truncated";
    public const string EventsProblemLabel = "Events.Label.Problem";
    public const string EventsProblemValue = "Events.Problem.Value";
    public const string EventsCount = "Events.Count";
    public const string EventsCause = "Events.Cause";
    public const string EventsRecurringLabel = "Events.Recurring.Label";
    public const string EventsBlueScreenTitle = "Events.BlueScreen.Title";
    public const string EventsBlueScreenText = "Events.BlueScreen.Text";
    public const string EventsShutdownTitle = "Events.Shutdown.Title";
    public const string EventsShutdownText = "Events.Shutdown.Text";
    public const string EventsDiskTitle = "Events.Disk.Title";
    public const string EventsDiskText = "Events.Disk.Text";
    public const string EventsHardwareTitle = "Events.Hardware.Title";
    public const string EventsHardwareText = "Events.Hardware.Text";
    public const string EventsDriverTitle = "Events.Driver.Title";
    public const string EventsDriverText = "Events.Driver.Text";
    public const string EventsGraphicsTitle = "Events.Graphics.Title";
    public const string EventsGraphicsText = "Events.Graphics.Text";
    public const string EventsServiceTitle = "Events.Service.Title";
    public const string EventsServiceText = "Events.Service.Text";
    public const string EventsApplicationTitle = "Events.Application.Title";
    public const string EventsApplicationText = "Events.Application.Text";
    public const string EventsUpdateTitle = "Events.Update.Title";
    public const string EventsUpdateText = "Events.Update.Text";
    public const string EventsCauseUnknown = "Events.Cause.Unknown";
    public const string EventsCauseDriver = "Events.Cause.Driver";
    public const string EventsCauseMemory = "Events.Cause.Memory";
    public const string EventsCauseDisk = "Events.Cause.Disk";
    public const string EventsCauseGraphics = "Events.Cause.Graphics";
    public const string EventsCauseHardware = "Events.Cause.Hardware";
    public const string EventsCauseSystemFiles = "Events.Cause.SystemFiles";
    public const string EventsCausePower = "Events.Cause.Power";
    public const string EventsCauseManual = "Events.Cause.Manual";
    public const string CliEventsExamining = "Cli.Events.Examining";
    public const string CliEventsInvalidDays = "Cli.Events.InvalidDays";

    /// <summary>All keys, used by tests to verify every resource file.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        AppTagline,
        MainWindowTitle,
        MainWindowWelcome,
        OverviewTitle,
        OverviewIntro,
        OverviewComputer,
        OverviewWindows,
        OverviewHardware,
        OverviewMemory,
        OverviewDisks,
        OverviewStartup,
        OverviewSecurity,
        OverviewNotAvailable,
        OverviewNotRead,
        OverviewNotReadBecause,
        OverviewYes,
        OverviewNo,
        OverviewNone,
        OverviewName,
        OverviewUser,
        OverviewAdministrator,
        OverviewDomain,
        OverviewManufacturer,
        OverviewModel,
        OverviewSerialNumber,
        OverviewEdition,
        OverviewVersion,
        OverviewBuild,
        OverviewArchitecture,
        OverviewInstalled,
        OverviewLastBoot,
        OverviewUptime,
        OverviewUptimeFormat,
        OverviewProcessor,
        OverviewProcessorDetail,
        OverviewMotherboard,
        OverviewBios,
        OverviewGraphics,
        OverviewDriver,
        OverviewInstalledMemory,
        OverviewAvailableMemory,
        OverviewModule,
        OverviewModuleSlot,
        OverviewDisk,
        OverviewVolumeDetail,
        OverviewHealthHealthy,
        OverviewHealthWarning,
        OverviewHealthUnhealthy,
        OverviewHealthUnknown,
        OverviewStartupItems,
        OverviewStartupDisabled,
        SecurityAntivirus,
        SecurityFirewall,
        SecurityUac,
        SecuritySecureBoot,
        SecurityTpm,
        SecurityBitLocker,
        SecurityAntivirusOk,
        SecurityAntivirusWarning,
        SecurityFirewallOk,
        SecurityFirewallWarning,
        SecurityUacOk,
        SecurityUacWarning,
        SecuritySecureBootOk,
        SecuritySecureBootWarning,
        SecurityTpmOk,
        SecurityTpmWarning,
        SecurityBitLockerOk,
        SecurityBitLockerWarning,
        SecurityUnknown,
        ReportTitle,
        ReportGenerated,
        ReportAttention,
        ReportNothingToCheck,
        ReportFooter,
        ReportFileSaved,
        OverviewScan,
        OverviewScanning,
        OverviewSaveReport,
        OverviewReportFileFilter,
        OverviewSaveFailed,
        OverviewScanFailed,
        OverviewDone,
        CliExamining,
        CliNotWindows,
        CliUnknownOption,
        CliReportNeedsFile,
        CliReportExists,
        CliReportFailed,
        CliUsage,
        CliUnknownCommand,
        SafetyReasonInvalidPath,
        SafetyReasonShortName,
        SafetyReasonInvalidKey,
        SafetyReasonProtected,
        SafetyReasonContainsProtected,
        SafetyReasonInsideProtected,
        SafetyReasonNotFound,
        SafetyReasonCheckFailed,
        SafetyReasonEarlierStepFailed,
        SafetyReasonChangedSinceBackup,
        SafetyReasonMovedSinceBackup,
        SafetyReasonThroughLink,
        SafetyReasonNetworkDrive,
        SafetyKindStopService,
        SafetyKindStartService,
        RepairServiceMissing,
        RepairServiceDisabled,
        RepairServiceAlreadyStopped,
        RepairServiceAlreadyRunning,
        RepairServiceStopped,
        RepairServiceStarted,
        RepairServiceStopTimeout,
        RepairServiceStartTimeout,
        RepairServiceRefused,
        RepairCommandRestartNeeded,
        SafetyKindDeleteFile,
        SafetyKindDeleteFolder,
        SafetyKindDeleteRegistryKey,
        SafetyOutcomeSimulated,
        SafetyOutcomeApplied,
        SafetyOutcomeBlocked,
        SafetyOutcomeNotFound,
        SafetyOutcomeCancelled,
        SafetyOutcomeFailed,
        SafetyDetailBackup,
        SafetyKindRestoreBackup,
        RestoreReasonNoBackup,
        RestoreReasonExists,
        RestoreReasonBadEntry,
        RestoreDetailDone,
        RestoreDetailLinks,
        SafetyDetailLinkOnly,
        SafetyConfirmChanges,
        SafetyConfirmSkipped,
        SafetyConfirmQuestion,
        SafetyConfirmAnswer,
        CliDeleteTitle,
        CliRestoreTitle,
        CliRestoreNone,
        CliRestoreHeader,
        CliRestoreHint,
        CliRestoreBadNumber,
        CliRestoreBackupGone,
        CliDeleteMissingTarget,
        CliSimulationNotice,
        CliCancelled,
        CliSummary,
        CliLogLocation,
        EventsSectionDiagnosis,
        EventsSectionRecurring,
        EventsPeriod,
        EventsPeriodValue,
        EventsNoProblemsLabel,
        EventsNoProblemsValue,
        EventsNoteLabel,
        EventsTruncated,
        EventsProblemLabel,
        EventsProblemValue,
        EventsCount,
        EventsCause,
        EventsRecurringLabel,
        EventsBlueScreenTitle,
        EventsBlueScreenText,
        EventsShutdownTitle,
        EventsShutdownText,
        EventsDiskTitle,
        EventsDiskText,
        EventsHardwareTitle,
        EventsHardwareText,
        EventsDriverTitle,
        EventsDriverText,
        EventsGraphicsTitle,
        EventsGraphicsText,
        EventsServiceTitle,
        EventsServiceText,
        EventsApplicationTitle,
        EventsApplicationText,
        EventsUpdateTitle,
        EventsUpdateText,
        EventsCauseUnknown,
        EventsCauseDriver,
        EventsCauseMemory,
        EventsCauseDisk,
        EventsCauseGraphics,
        EventsCauseHardware,
        EventsCauseSystemFiles,
        EventsCausePower,
        EventsCauseManual,
        CliEventsExamining,
        CliEventsInvalidDays,
        ThemeLabel,
        ThemeSystem,
        ThemeLight,
        ThemeDark,
        StateWorking,
        ReportStatusGood,
        ReportStatusWarning,
        NavOverview,
        NavEvents,
        StateErrorTitle,
        StateRetry,
        OverviewEmpty,
        OverviewQuickActions,
        OverviewQuickActionsHint,
        EventsTitle,
        EventsIntro,
        EventsScan,
        EventsPeriodChoice,
        EventsDaysChoice,
        EventsTileNone,
        EventsTileTimes,
        EventsTileLast,
        EventsTableRecurring,
        EventsTableRecurringText,
        EventsColKind,
        EventsColDetail,
        EventsColCount,
        EventsColLast,
        EventsColCause,
        EventsFilterHint,
        EventsSelectRow,
        EventsTableTitle,
        EventsEmpty,
        EventsScanning,
        EventsDone,
        EventsScanFailed,
        .. RepairKeys(),
        .. ActivityKeys(),
        .. NetworkKeys(),
        .. BatteryKeys(),
        .. AdviceKeys(),
        .. StartupKeys(),
        .. LayoutKeys(),
        .. ProgramKeys(),
        .. CleanupKeys(),
        .. PrinterKeys(),
        .. ProfileKeys(),
        .. ProfileDeleteKeys(),
        .. ProfileRepairKeys(),
        .. UpdateKeys(),
        .. ConfirmKeys(),
        .. ReportKeys(),
    ];
}
