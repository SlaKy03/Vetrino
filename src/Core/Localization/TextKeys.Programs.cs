namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string SafetyKindUninstallProgram = "Safety.Kind.UninstallProgram";
    public const string ProgramsReasonProtected = "Programs.Reason.Protected";
    public const string ProgramsReasonNoRemove = "Programs.Reason.NoRemove";
    public const string ProgramsReasonNoUninstaller = "Programs.Reason.NoUninstaller";
    public const string ProgramsReasonUninstallerMissing = "Programs.Reason.UninstallerMissing";
    public const string ProgramsReasonUnreadable = "Programs.Reason.Unreadable";
    public const string ProgramsReasonGone = "Programs.Reason.Gone";
    public const string ProgramsCancelledByUser = "Programs.CancelledByUser";
    public const string ProgramsUninstallerFailed = "Programs.UninstallerFailed";
    public const string ProgramsStillInstalled = "Programs.StillInstalled";
    public const string ProgramsDetailRemoved = "Programs.Detail.Removed";
    public const string ProgramsPlanUninstall = "Programs.Plan.Uninstall";
    public const string ProgramsPlanLeftovers = "Programs.Plan.Leftovers";
    public const string CliProgramsLeftoversFound = "Cli.Programs.LeftoversFound";
    public const string ProgramsProblem = "Programs.Problem";
    public const string ProgramsProtectedShort = "Programs.ProtectedShort";
    public const string ProgramsNoUninstallerShort = "Programs.NoUninstallerShort";
    public const string ProgramsSharedRuntimeHint = "Programs.SharedRuntimeHint";
    public const string ProgramsTitle = "Programs.Title";
    public const string ProgramsInstalledOn = "Programs.InstalledOn";
    public const string ProgramsNone = "Programs.None";
    public const string ProgramsNeedsAdmin = "Programs.NeedsAdmin";
    public const string CliProgramsHint = "Cli.Programs.Hint";
    public const string CliProgramsUnknownId = "Cli.Programs.UnknownId";
    public const string CliProgramsMissingId = "Cli.Programs.MissingId";
    public const string CliProgramsOneAtATime = "Cli.Programs.OneAtATime";

    public const string NavPrograms = "Nav.Programs";
    public const string ProgramsIntro = "Programs.Intro";
    public const string ProgramsRead = "Programs.Read";
    public const string ProgramsFilterHint = "Programs.FilterHint";
    public const string ProgramsModeLabel = "Programs.ModeLabel";
    public const string ProgramsModeApply = "Programs.ModeApply";
    public const string ProgramsSimulateOnly = "Programs.SimulateOnly";
    public const string ProgramsEmpty = "Programs.Empty";
    public const string ProgramsLoading = "Programs.Loading";
    public const string ProgramsDone = "Programs.Done";
    public const string ProgramsDoneFiltered = "Programs.DoneFiltered";
    public const string ProgramsNoMatch = "Programs.NoMatch";
    public const string ProgramsFailed = "Programs.Failed";
    public const string ProgramsUninstall = "Programs.Uninstall";
    public const string ProgramsRiskSafe = "Programs.Risk.Safe";
    public const string ProgramsRiskRuntime = "Programs.Risk.Runtime";
    public const string ProgramsRiskSensitive = "Programs.Risk.Sensitive";
    public const string ProgramsRiskDriver = "Programs.Risk.Driver";
    public const string ProgramsRiskProtected = "Programs.Risk.Protected";
    public const string ProgramsRiskNoUninstaller = "Programs.Risk.NoUninstaller";
    public const string ProgramsRiskRestart = "Programs.Risk.Restart";
    public const string ProgramsColSafety = "Programs.Col.Safety";
    public const string ProgramsColRestart = "Programs.Col.Restart";
    public const string ProgramsUninstallSelected = "Programs.UninstallSelected";
    public const string ProgramsColName = "Programs.Col.Name";
    public const string ProgramsColVersion = "Programs.Col.Version";
    public const string ProgramsColPublisher = "Programs.Col.Publisher";
    public const string ProgramsColInstalled = "Programs.Col.Installed";
    public const string ProgramsColSize = "Programs.Col.Size";
    public const string ProgramsColType = "Programs.Col.Type";
    public const string ProgramsColScope = "Programs.Col.Scope";
    public const string ProgramsScopeMachine = "Programs.Scope.Machine";
    public const string ProgramsScopeMachine32 = "Programs.Scope.Machine32";
    public const string ProgramsScopeUser = "Programs.Scope.User";
    public const string ProgramsSelectOne = "Programs.SelectOne";

    private static string[] ProgramKeys() =>
    [
        SafetyKindUninstallProgram,
        ProgramsReasonProtected,
        ProgramsReasonNoRemove,
        ProgramsReasonNoUninstaller,
        ProgramsReasonUninstallerMissing,
        ProgramsReasonUnreadable,
        ProgramsReasonGone,
        ProgramsCancelledByUser,
        ProgramsUninstallerFailed,
        ProgramsStillInstalled,
        ProgramsDetailRemoved,
        ProgramsPlanUninstall,
        ProgramsPlanLeftovers,
        CliProgramsLeftoversFound,
        ProgramsProblem,
        ProgramsProtectedShort,
        ProgramsNoUninstallerShort,
        ProgramsSharedRuntimeHint,
        ProgramsTitle,
        ProgramsInstalledOn,
        ProgramsNone,
        ProgramsNeedsAdmin,
        CliProgramsHint,
        CliProgramsUnknownId,
        CliProgramsMissingId,
        CliProgramsOneAtATime,
        NavPrograms,
        ProgramsIntro,
        ProgramsRead,
        ProgramsFilterHint,
        ProgramsModeLabel,
        ProgramsModeApply,
        ProgramsSimulateOnly,
        ProgramsEmpty,
        ProgramsLoading,
        ProgramsDone,
        ProgramsDoneFiltered,
        ProgramsNoMatch,
        ProgramsFailed,
        ProgramsUninstall,
        ProgramsRiskSafe,
        ProgramsRiskRuntime,
        ProgramsRiskSensitive,
        ProgramsRiskDriver,
        ProgramsRiskProtected,
        ProgramsRiskNoUninstaller,
        ProgramsRiskRestart,
        ProgramsColSafety,
        ProgramsColRestart,
        ProgramsUninstallSelected,
        ProgramsColName,
        ProgramsColVersion,
        ProgramsColPublisher,
        ProgramsColInstalled,
        ProgramsColSize,
        ProgramsColType,
        ProgramsColScope,
        ProgramsScopeMachine,
        ProgramsScopeMachine32,
        ProgramsScopeUser,
        ProgramsSelectOne,
    ];
}
