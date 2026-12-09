namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string SafetyReasonCheckFailed = "Safety.Reason.CheckFailed";
    public const string SafetyReasonChangedSinceBackup = "Safety.Reason.ChangedSinceBackup";
    public const string SafetyReasonThroughLink = "Safety.Reason.ThroughLink";
    public const string SafetyReasonNetworkDrive = "Safety.Reason.NetworkDrive";

    private static string[] SafetyKeys() =>
    [
        SafetyReasonCheckFailed,
        SafetyReasonChangedSinceBackup,
        SafetyReasonThroughLink,
        SafetyReasonNetworkDrive,
    ];
}
