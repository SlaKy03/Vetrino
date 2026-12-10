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
    ];
}
