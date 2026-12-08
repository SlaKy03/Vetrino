namespace Vetrino.Core.Localization;

/// <summary>
/// Stable keys of every user-facing string. A key never changes when its
/// English text changes, so translations do not break.
/// </summary>
public static class TextKeys
{
    public const string AppTagline = "App.Tagline";

    public const string MainWindowTitle = "MainWindow.Title";
    public const string MainWindowWelcome = "MainWindow.Welcome";
    public const string MainWindowComingSoon = "MainWindow.ComingSoon";

    public const string CliUsage = "Cli.Usage";
    public const string CliUnknownCommand = "Cli.UnknownCommand";
    public const string SafetyReasonInvalidPath = "Safety.Reason.InvalidPath";
    public const string SafetyReasonShortName = "Safety.Reason.ShortName";
    public const string SafetyReasonInvalidKey = "Safety.Reason.InvalidKey";
    public const string SafetyReasonProtected = "Safety.Reason.Protected";
    public const string SafetyReasonContainsProtected = "Safety.Reason.ContainsProtected";
    public const string SafetyReasonInsideProtected = "Safety.Reason.InsideProtected";
    public const string SafetyReasonNotFound = "Safety.Reason.NotFound";
    public const string SafetyKindDeleteFile = "Safety.Kind.DeleteFile";
    public const string SafetyKindDeleteFolder = "Safety.Kind.DeleteFolder";
    public const string SafetyKindDeleteRegistryKey = "Safety.Kind.DeleteRegistryKey";
    public const string SafetyOutcomeSimulated = "Safety.Outcome.Simulated";
    public const string SafetyOutcomeApplied = "Safety.Outcome.Applied";
    public const string SafetyOutcomeBlocked = "Safety.Outcome.Blocked";
    public const string SafetyOutcomeNotFound = "Safety.Outcome.NotFound";
    public const string SafetyOutcomeCancelled = "Safety.Outcome.Cancelled";
    public const string SafetyOutcomeFailed = "Safety.Outcome.Failed";
    public const string SafetyDetailBackup = "Safety.Detail.Backup";
    public const string SafetyDetailLinkOnly = "Safety.Detail.LinkOnly";
    public const string SafetyConfirmChanges = "Safety.Confirm.Changes";
    public const string SafetyConfirmSkipped = "Safety.Confirm.Skipped";
    public const string SafetyConfirmQuestion = "Safety.Confirm.Question";
    public const string SafetyConfirmAnswer = "Safety.Confirm.Answer";
    public const string CliDeleteTitle = "Cli.Delete.Title";
    public const string CliDeleteMissingTarget = "Cli.Delete.MissingTarget";
    public const string CliSimulationNotice = "Cli.SimulationNotice";
    public const string CliCancelled = "Cli.Cancelled";
    public const string CliSummary = "Cli.Summary";
    public const string CliLogLocation = "Cli.LogLocation";

    /// <summary>All keys, used by tests to verify every resource file.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        AppTagline,
        MainWindowTitle,
        MainWindowWelcome,
        MainWindowComingSoon,
        CliUsage,
        CliUnknownCommand,
        SafetyReasonInvalidPath,
        SafetyReasonShortName,
        SafetyReasonInvalidKey,
        SafetyReasonProtected,
        SafetyReasonContainsProtected,
        SafetyReasonInsideProtected,
        SafetyReasonNotFound,
        SafetyKindDeleteFile,
        SafetyKindDeleteFolder,
        SafetyKindDeleteRegistryKey,
        SafetyOutcomeSimulated,
        SafetyOutcomeApplied,
        SafetyOutcomeBlocked,
        SafetyOutcomeNotFound,
        SafetyOutcomeCancelled,
        SafetyOutcomeFailed,
        SafetyDetailBackup,
        SafetyDetailLinkOnly,
        SafetyConfirmChanges,
        SafetyConfirmSkipped,
        SafetyConfirmQuestion,
        SafetyConfirmAnswer,
        CliDeleteTitle,
        CliDeleteMissingTarget,
        CliSimulationNotice,
        CliCancelled,
        CliSummary,
        CliLogLocation,
    ];
}
