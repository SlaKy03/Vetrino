namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string NavProfiles = "Nav.Profiles";
    public const string ProfilesTitle = "Profiles.Title";
    public const string ProfilesIntro = "Profiles.Intro";
    public const string ProfilesRead = "Profiles.Read";
    public const string ProfilesLoading = "Profiles.Loading";
    public const string ProfilesEmpty = "Profiles.Empty";
    public const string ProfilesNone = "Profiles.None";
    public const string ProfilesFailed = "Profiles.Failed";
    public const string ProfilesProblem = "Profiles.Problem";
    public const string ProfilesNeedsAdmin = "Profiles.NeedsAdmin";
    public const string ProfilesDone = "Profiles.Done";
    public const string ProfilesServiceHidden = "Profiles.ServiceHidden";
    public const string ProfilesColAccount = "Profiles.Col.Account";
    public const string ProfilesColFolder = "Profiles.Col.Folder";
    public const string ProfilesColSize = "Profiles.Col.Size";
    public const string ProfilesColLastUsed = "Profiles.Col.LastUsed";
    public const string ProfilesColStatus = "Profiles.Col.Status";
    public const string ProfilesStatusCurrent = "Profiles.Status.Current";
    public const string ProfilesStatusSignedIn = "Profiles.Status.SignedIn";
    public const string ProfilesStatusMissing = "Profiles.Status.Missing";
    public const string ProfilesStatusTemporary = "Profiles.Status.Temporary";
    public const string ProfilesStatusUnknownAccount = "Profiles.Status.UnknownAccount";
    public const string ProfilesSizeAtLeast = "Profiles.SizeAtLeast";
    public const string ProfilesSizeMeasuring = "Profiles.SizeMeasuring";
    public const string ProfilesMeasuring = "Profiles.Measuring";
    public const string ProfilesNever = "Profiles.Never";
    public const string ProfilesReadOnlyNote = "Profiles.ReadOnlyNote";
    public const string CliProfilesHeader = "Cli.Profiles.Header";

    private static string[] ProfileKeys() =>
    [
        NavProfiles,
        ProfilesTitle,
        ProfilesIntro,
        ProfilesRead,
        ProfilesLoading,
        ProfilesEmpty,
        ProfilesNone,
        ProfilesFailed,
        ProfilesProblem,
        ProfilesNeedsAdmin,
        ProfilesDone,
        ProfilesServiceHidden,
        ProfilesColAccount,
        ProfilesColFolder,
        ProfilesColSize,
        ProfilesColLastUsed,
        ProfilesColStatus,
        ProfilesStatusCurrent,
        ProfilesStatusSignedIn,
        ProfilesStatusMissing,
        ProfilesStatusTemporary,
        ProfilesStatusUnknownAccount,
        ProfilesSizeAtLeast,
        ProfilesSizeMeasuring,
        ProfilesMeasuring,
        ProfilesNever,
        ProfilesReadOnlyNote,
        CliProfilesHeader,
    ];
}
