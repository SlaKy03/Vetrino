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

    /// <summary>All keys, used by tests to verify every resource file.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        AppTagline,
        MainWindowTitle,
        MainWindowWelcome,
        MainWindowComingSoon,
        CliUsage,
        CliUnknownCommand,
    ];
}
