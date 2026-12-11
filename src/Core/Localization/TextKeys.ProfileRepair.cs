namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string SafetyKindRepairProfile = "Safety.Kind.RepairProfile";
    public const string ProfilesRepairPlanTitle = "Profiles.Repair.PlanTitle";
    public const string ProfilesReasonNotLeftover = "Profiles.Reason.NotLeftover";
    public const string ProfilesReasonNoFolder = "Profiles.Reason.NoFolder";
    public const string ProfilesReasonNoSettings = "Profiles.Reason.NoSettings";
    public const string ProfilesReasonOtherProfile = "Profiles.Reason.OtherProfile";
    public const string ProfilesRepairDetail = "Profiles.Repair.Detail";
    public const string ProfilesRepairNotKept = "Profiles.Repair.NotKept";
    public const string ProfilesRepairSelected = "Profiles.Repair.Selected";
    public const string ProfilesRepairHint = "Profiles.Repair.Hint";
    public const string ProfilesRepairDone = "Profiles.Repair.Done";
    public const string CliProfilesRepairHint = "Cli.Profiles.RepairHint";

    private static string[] ProfileRepairKeys() =>
    [
        SafetyKindRepairProfile,
        ProfilesRepairPlanTitle,
        ProfilesReasonNotLeftover,
        ProfilesReasonNoFolder,
        ProfilesReasonNoSettings,
        ProfilesReasonOtherProfile,
        ProfilesRepairDetail,
        ProfilesRepairNotKept,
        ProfilesRepairSelected,
        ProfilesRepairHint,
        ProfilesRepairDone,
        CliProfilesRepairHint,
    ];
}
