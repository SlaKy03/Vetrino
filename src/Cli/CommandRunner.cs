using Vetrino.Core;
using Vetrino.Core.Localization;

namespace Vetrino.Cli;

/// <summary>
/// Parses the command line and runs the matching command.
/// Kept free of Console calls so it can be tested.
/// </summary>
internal static class CommandRunner
{
    internal const int Success = 0;
    internal const int UsageError = 2;

    internal static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        var command = args.Count == 0 ? "help" : args[0].ToLowerInvariant();

        switch (command)
        {
            case "help" or "--help" or "-h" or "/?":
                output.WriteLine($"{AppInfo.Name} {AppInfo.Version}");
                output.WriteLine(Text.Get(TextKeys.AppTagline));
                output.WriteLine();
                output.WriteLine(Text.Get(TextKeys.CliUsage));
                return Success;

            case "version" or "--version":
                output.WriteLine(AppInfo.Version);
                return Success;

            default:
                error.WriteLine(Text.Format(TextKeys.CliUnknownCommand, args[0]));
                error.WriteLine();
                error.WriteLine(Text.Get(TextKeys.CliUsage));
                return UsageError;
        }
    }
}
