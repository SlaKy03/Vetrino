namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string NavActivity = "Nav.Activity";
    public const string ActivityTitle = "Activity.Title";
    public const string ActivityIntro = "Activity.Intro";
    public const string ActivityRefresh = "Activity.Refresh";
    public const string ActivityEmpty = "Activity.Empty";
    public const string ActivityRunBy = "Activity.RunBy";
    public const string ActivityRunByValue = "Activity.RunByValue";
    public const string ActivityLoading = "Activity.Loading";
    public const string ActivityDone = "Activity.Done";
    public const string ActivityNone = "Activity.None";
    public const string ActivityFailed = "Activity.Failed";
    public const string ActivityRunTitle = "Activity.RunTitle";
    public const string ActivityShow = "Activity.Show";
    public const string ActivityCategoryAll = "Activity.Category.All";
    public const string ActivityCategoryCleanup = "Activity.Category.Cleanup";
    public const string ActivityCategoryRepairs = "Activity.Category.Repairs";
    public const string ActivityCategoryStartup = "Activity.Category.Startup";
    public const string ActivityCategoryPrograms = "Activity.Category.Programs";
    public const string ActivityOnlyProblems = "Activity.OnlyProblems";
    public const string ActivitySearchHint = "Activity.SearchHint";
    public const string ActivityDoneFiltered = "Activity.DoneFiltered";
    public const string ActivityNoneFiltered = "Activity.NoneFiltered";

    private static string[] ActivityKeys() =>
    [
        NavActivity,
        ActivityTitle,
        ActivityIntro,
        ActivityRefresh,
        ActivityEmpty,
        ActivityRunBy,
        ActivityRunByValue,
        ActivityLoading,
        ActivityDone,
        ActivityNone,
        ActivityFailed,
        ActivityRunTitle,
        ActivityShow,
        ActivityCategoryAll,
        ActivityCategoryCleanup,
        ActivityCategoryRepairs,
        ActivityCategoryStartup,
        ActivityCategoryPrograms,
        ActivityOnlyProblems,
        ActivitySearchHint,
        ActivityDoneFiltered,
        ActivityNoneFiltered,
    ];
}
