using Vetrino.Core;
using Vetrino.Core.Cleanup;
using Vetrino.Core.Events;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Printers;
using Vetrino.Core.Profiles;
using Vetrino.Core.Programs;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Startup;
using Vetrino.Core.Updates;

namespace Vetrino.Cli;

/// <summary>
/// Parses the command line and runs the matching command.
/// Kept free of Console calls so it can be tested.
/// </summary>
internal static class CommandRunner
{
    internal const int Success = 0;
    internal const int Failure = 1;
    internal const int UsageError = 2;

    internal static int Run(
        IReadOnlyList<string> args,
        TextReader input,
        TextWriter output,
        TextWriter error,
        Func<SafetyServices>? services = null,
        Func<IOverviewSource>? overviewSource = null,
        string? reportDirectory = null,
        Func<IEventSource>? eventSource = null,
        Func<SafetyServices, RepairPlanner>? repairPlanner = null,
        Func<StartupPlanner>? startupPlanner = null,
        Func<ProgramPlanner>? programPlanner = null,
        Func<SafetyServices, CleanupPlanner>? cleanupPlanner = null,
        Func<IUpdateSource>? updateSource = null,
        Func<ProfilePlanner>? profilePlanner = null,
        Func<SafetyServices, PrinterPlanner>? printerPlanner = null)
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

            case "delete":
                return DeleteCommand.Run([.. args.Skip(1)], input, output, error, services ?? (() => SafetyServices.CreateDefault()));

            case "restore":
                return RestoreCommand.Run([.. args.Skip(1)], input, output, error, services ?? (() => SafetyServices.CreateDefault()));

            case "repair":
                return RepairCommand.Run(
                    [.. args.Skip(1)],
                    input,
                    output,
                    error,
                    services ?? (() => SafetyServices.CreateDefault()),
                    repairPlanner ?? RepairPlanner.CreateDefault);

            case "startup":
                return StartupCommand.Run(
                    [.. args.Skip(1)],
                    input,
                    output,
                    error,
                    services ?? (() => SafetyServices.CreateDefault()),
                    startupPlanner ?? StartupPlanner.CreateDefault);

            case "programs":
                return ProgramsCommand.Run(
                    [.. args.Skip(1)],
                    input,
                    output,
                    error,
                    services ?? (() => SafetyServices.CreateDefault()),
                    programPlanner ?? ProgramPlanner.CreateDefault);

            case "profiles":
                return ProfilesCommand.Run(
                    [.. args.Skip(1)],
                    input,
                    output,
                    error,
                    services ?? (() => SafetyServices.CreateDefault()),
                    profilePlanner ?? ProfilePlanner.CreateDefault);

            case "cleanup":
                return CleanupCommand.Run(
                    [.. args.Skip(1)],
                    input,
                    output,
                    error,
                    services ?? (() => SafetyServices.CreateDefault()),
                    cleanupPlanner ?? CleanupPlanner.CreateDefault);

            case "printers":
                return PrintersCommand.Run(
                    [.. args.Skip(1)],
                    input,
                    output,
                    error,
                    services ?? (() => SafetyServices.CreateDefault()),
                    printerPlanner ?? (_ => PrinterPlanner.CreateDefault()));

            case "overview":
                return OverviewCommand.Run(output, error, overviewSource ?? (() => OverviewSources.CreateDefault()));

            case "report":
                // A caller that supplies its own overview source (tests) gets the real event logs only if it asks for them.
                var reportEvents = eventSource;
                if (reportEvents is null && overviewSource is null)
                {
                    reportEvents = () => EventSources.CreateDefault();
                }

                return ReportCommand.Run([.. args.Skip(1)], output, error, overviewSource ?? (() => OverviewSources.CreateDefault()), reportEvents, reportDirectory, services);

            case "events":
                return EventsCommand.Run([.. args.Skip(1)], output, error, eventSource ?? (() => EventSources.CreateDefault()));

            case "updates":
                return UpdatesCommand.Run([.. args.Skip(1)], output, error, updateSource ?? (() => UpdateSources.CreateDefault()));

            default:
                error.WriteLine(Text.Format(TextKeys.CliUnknownCommand, args[0]));
                error.WriteLine();
                error.WriteLine(Text.Get(TextKeys.CliUsage));
                return UsageError;
        }
    }
}
