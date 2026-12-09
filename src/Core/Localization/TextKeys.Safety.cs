namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string SafetyReasonCheckFailed = "Safety.Reason.CheckFailed";
    public const string SafetyReasonChangedSinceBackup = "Safety.Reason.ChangedSinceBackup";

    private static string[] SafetyKeys() =>
    [
        SafetyReasonCheckFailed,
        SafetyReasonChangedSinceBackup,
    ];
}
