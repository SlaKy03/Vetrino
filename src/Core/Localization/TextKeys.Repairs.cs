namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string SafetyKindRunCommand = "Safety.Kind.RunCommand";
    public const string SafetyKindRenameFolder = "Safety.Kind.RenameFolder";
    public const string SafetyKindCreateRestorePoint = "Safety.Kind.CreateRestorePoint";
    public const string RepairRestorePointTitle = "Repair.RestorePoint.Title";
    public const string RepairRestorePointText = "Repair.RestorePoint.Text";
    public const string RepairRestorePointName = "Repair.RestorePoint.Name";
    public const string RestorePointCreated = "RestorePoint.Created";
    public const string RestorePointNotCreated = "RestorePoint.NotCreated";
    public const string RestorePointRefused = "RestorePoint.Refused";
    public const string RestorePointUnavailable = "RestorePoint.Unavailable";
    public const string RestorePointTurnedOff = "RestorePoint.TurnedOff";
    public const string CbsRepaired = "Cbs.Repaired";
    public const string CbsNotRepaired = "Cbs.NotRepaired";
    public const string CbsNothingListed = "Cbs.NothingListed";
    public const string CbsUnreadable = "Cbs.Unreadable";
    public const string CbsMore = "Cbs.More";
    public const string SafetyReasonNotWindows = "Safety.Reason.NotWindows";
    public const string SafetyReasonNeedsAdmin = "Safety.Reason.NeedsAdmin";
    public const string SafetyReasonProgramMissing = "Safety.Reason.ProgramMissing";
    public const string SafetyReasonFolderNotAllowed = "Safety.Reason.FolderNotAllowed";
    public const string SafetyDetailRenamed = "Safety.Detail.Renamed";
    public const string RepairCommandSucceeded = "Repair.Command.Succeeded";
    public const string RepairCommandFailed = "Repair.Command.Failed";
    public const string RepairCommandNoOutput = "Repair.Command.NoOutput";
    public const string RepairCommandNotStarted = "Repair.Command.NotStarted";
    public const string RepairCommandStopped = "Repair.Command.Stopped";
    public const string RepairCommandTimedOut = "Repair.Command.TimedOut";
    public const string RepairReasonStopped = "Repair.Reason.Stopped";
    public const string RepairSystemFilesTitle = "Repair.SystemFiles.Title";
    public const string RepairSystemFilesText = "Repair.SystemFiles.Text";
    public const string RepairComponentStoreTitle = "Repair.ComponentStore.Title";
    public const string RepairComponentStoreText = "Repair.ComponentStore.Text";
    public const string RepairWindowsUpdateTitle = "Repair.WindowsUpdate.Title";
    public const string RepairWindowsUpdateText = "Repair.WindowsUpdate.Text";
    public const string RepairWindowsUpdateWarning = "Repair.WindowsUpdate.Warning";
    public const string RepairDnsTitle = "Repair.Dns.Title";
    public const string RepairDnsText = "Repair.Dns.Text";
    public const string RepairNetworkTitle = "Repair.Network.Title";
    public const string RepairNetworkText = "Repair.Network.Text";
    public const string RepairNetworkWarning = "Repair.Network.Warning";
    public const string SafetyKindSaveNetworkSettings = "Safety.Kind.SaveNetworkSettings";
    public const string RepairNetworkCopyTarget = "Repair.Network.CopyTarget";
    public const string RepairNetworkCopyStatic = "Repair.Network.CopyStatic";
    public const string RepairNetworkCopySaved = "Repair.Network.CopySaved";
    public const string RepairNetworkCopyFailed = "Repair.Network.CopyFailed";
    public const string RepairTempTitle = "Repair.Temp.Title";
    public const string RepairTempText = "Repair.Temp.Text";
    public const string RepairRestartNeeded = "Repair.RestartNeeded";
    public const string RepairSlow = "Repair.Slow";
    public const string RepairNothingToDo = "Repair.NothingToDo";
    public const string RepairReportSimulated = "Repair.Report.Simulated";
    public const string CliRepairList = "Cli.Repair.List";
    public const string CliRepairUnknown = "Cli.Repair.Unknown";
    public const string CliRepairOutput = "Cli.Repair.Output";
    public const string CliReportActionsInvalid = "Cli.Report.ActionsInvalid";
    public const string NavRepairs = "Nav.Repairs";
    public const string RepairsTitle = "Repairs.Title";
    public const string RepairsIntro = "Repairs.Intro";
    public const string RepairsSimulate = "Repairs.Simulate";
    public const string RepairsRun = "Repairs.Run";
    public const string RepairsNeedsAdmin = "Repairs.NeedsAdmin";
    public const string RepairsRestartAdmin = "Repairs.RestartAdmin";
    public const string RepairsRestartFailed = "Repairs.RestartFailed";
    public const string RepairsBusyClosing = "Repairs.BusyClosing";
    public const string RepairsBusyWait = "Repairs.BusyWait";
    public const string RepairsOutputTitle = "Repairs.OutputTitle";
    public const string RepairsRunning = "Repairs.Running";
    public const string RepairsSimulating = "Repairs.Simulating";
    public const string RepairsDone = "Repairs.Done";
    public const string RepairsSimulationDone = "Repairs.SimulationDone";
    public const string RepairsCancelled = "Repairs.Cancelled";
    public const string RepairsStop = "Repairs.Stop";
    public const string RepairsStopConfirm = "Repairs.StopConfirm";
    public const string RepairsStopping = "Repairs.Stopping";
    public const string RepairsFailed = "Repairs.Failed";
    public const string ConfirmTitle = "Confirm.Title";
    public const string ConfirmQuestion = "Confirm.Question";
    public const string ConfirmAccept = "Confirm.Accept";
    public const string ConfirmCancel = "Confirm.Cancel";

    private static string[] RepairKeys() =>
    [
        SafetyKindCreateRestorePoint,
        RepairRestorePointTitle,
        RepairRestorePointText,
        RepairRestorePointName,
        RestorePointCreated,
        RestorePointNotCreated,
        RestorePointRefused,
        RestorePointUnavailable,
        RestorePointTurnedOff,
        CbsRepaired,
        CbsNotRepaired,
        CbsNothingListed,
        CbsUnreadable,
        CbsMore,
        SafetyKindRunCommand,
        SafetyKindRenameFolder,
        SafetyReasonNotWindows,
        SafetyReasonNeedsAdmin,
        SafetyReasonProgramMissing,
        SafetyReasonFolderNotAllowed,
        SafetyDetailRenamed,
        RepairCommandSucceeded,
        RepairCommandFailed,
        RepairCommandNoOutput,
        RepairCommandNotStarted,
        RepairCommandStopped,
        RepairCommandTimedOut,
        RepairReasonStopped,
        RepairSystemFilesTitle,
        RepairSystemFilesText,
        RepairComponentStoreTitle,
        RepairComponentStoreText,
        RepairWindowsUpdateTitle,
        RepairWindowsUpdateText,
        RepairWindowsUpdateWarning,
        RepairDnsTitle,
        RepairDnsText,
        RepairNetworkTitle,
        RepairNetworkText,
        RepairNetworkWarning,
        SafetyKindSaveNetworkSettings,
        RepairNetworkCopyTarget,
        RepairNetworkCopyStatic,
        RepairNetworkCopySaved,
        RepairNetworkCopyFailed,
        RepairTempTitle,
        RepairTempText,
        RepairRestartNeeded,
        RepairSlow,
        RepairNothingToDo,
        RepairReportSimulated,
        CliRepairList,
        CliRepairUnknown,
        CliRepairOutput,
        CliReportActionsInvalid,
        NavRepairs,
        RepairsTitle,
        RepairsIntro,
        RepairsSimulate,
        RepairsRun,
        RepairsNeedsAdmin,
        RepairsRestartAdmin,
        RepairsRestartFailed,
        RepairsBusyClosing,
        RepairsBusyWait,
        RepairsOutputTitle,
        RepairsRunning,
        RepairsSimulating,
        RepairsDone,
        RepairsSimulationDone,
        RepairsCancelled,
        RepairsStop,
        RepairsStopConfirm,
        RepairsStopping,
        RepairsFailed,
        ConfirmTitle,
        ConfirmQuestion,
        ConfirmAccept,
        ConfirmCancel,
    ];
}
