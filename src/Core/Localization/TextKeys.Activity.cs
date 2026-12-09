namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string NavActivity = "Nav.Activity";
    public const string ActivityTitle = "Activity.Title";
    public const string ActivityIntro = "Activity.Intro";
    public const string ActivityRefresh = "Activity.Refresh";
    public const string ActivityEmpty = "Activity.Empty";
    public const string ActivityLoading = "Activity.Loading";
    public const string ActivityDone = "Activity.Done";
    public const string ActivityNone = "Activity.None";
    public const string ActivityFailed = "Activity.Failed";
    public const string ActivityRunTitle = "Activity.RunTitle";

    private static string[] ActivityKeys() =>
    [
        NavActivity,
        ActivityTitle,
        ActivityIntro,
        ActivityRefresh,
        ActivityEmpty,
        ActivityLoading,
        ActivityDone,
        ActivityNone,
        ActivityFailed,
        ActivityRunTitle,
    ];
}
