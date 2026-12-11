namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string SafetyKindDeleteProfile = "Safety.Kind.DeleteProfile";
    public const string ProfilesPlanTitle = "Profiles.Plan.Title";
    public const string ProfilesReasonCurrent = "Profiles.Reason.Current";
    public const string ProfilesReasonSignedIn = "Profiles.Reason.SignedIn";
    public const string ProfilesReasonBuiltIn = "Profiles.Reason.BuiltIn";
    public const string ProfilesReasonService = "Profiles.Reason.Service";
    public const string ProfilesReasonTemporary = "Profiles.Reason.Temporary";
    public const string ProfilesReasonOutside = "Profiles.Reason.Outside";
    public const string ProfilesReasonNoRoot = "Profiles.Reason.NoRoot";
    public const string ProfilesReasonGone = "Profiles.Reason.Gone";
    public const string ProfilesDetailDeleted = "Profiles.Detail.Deleted";
    public const string ProfilesStillListed = "Profiles.StillListed";
    public const string ProfilesDeleteSelected = "Profiles.DeleteSelected";
    public const string ProfilesSelectUnused = "Profiles.SelectUnused";
    public const string ProfilesSelectUnusedHint = "Profiles.SelectUnusedHint";
    public const string ProfilesSelectOne = "Profiles.SelectOne";
    public const string ProfilesSelectedCount = "Profiles.SelectedCount";
    public const string ProfilesDeleteWarning = "Profiles.DeleteWarning";
    public const string ProfilesDeleteDone = "Profiles.DeleteDone";
    public const string ProfilesDeleteSimulated = "Profiles.DeleteSimulated";
    public const string ProfilesDeleteCancelled = "Profiles.DeleteCancelled";
    public const string ProfilesDeleteFailed = "Profiles.DeleteFailed";
    public const string CliProfilesMissingId = "Cli.Profiles.MissingId";
    public const string CliProfilesUnknownId = "Cli.Profiles.UnknownId";

    private static string[] ProfileDeleteKeys() =>
    [
        SafetyKindDeleteProfile,
        ProfilesPlanTitle,
        ProfilesReasonCurrent,
        ProfilesReasonSignedIn,
        ProfilesReasonBuiltIn,
        ProfilesReasonService,
        ProfilesReasonTemporary,
        ProfilesReasonOutside,
        ProfilesReasonNoRoot,
        ProfilesReasonGone,
        ProfilesDetailDeleted,
        ProfilesStillListed,
        ProfilesDeleteSelected,
        ProfilesSelectUnused,
        ProfilesSelectUnusedHint,
        ProfilesSelectOne,
        ProfilesSelectedCount,
        ProfilesDeleteWarning,
        ProfilesDeleteDone,
        ProfilesDeleteSimulated,
        ProfilesDeleteCancelled,
        ProfilesDeleteFailed,
        CliProfilesMissingId,
        CliProfilesUnknownId,
    ];
}
