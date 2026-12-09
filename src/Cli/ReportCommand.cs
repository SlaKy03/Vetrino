using Vetrino.Core.Events;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Overview.Report;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;

namespace Vetrino.Cli;

/// <summary>
/// <c>report [--output &lt;file&gt;] [--force] [--days &lt;n&gt;] [--no-events] [--actions &lt;n&gt;]</c>: saves the overview and the
/// event log diagnosis as an HTML report, with the actions of the last n days when <c>--actions</c> is given.
/// It never replaces an existing file unless <c>--force</c> is given.
/// Without an event source (<paramref name="events"/> is <see langword="null"/>) the diagnosis is left out.
/// </summary>
internal static class ReportCommand
{
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error, Func<IOverviewSource> source, Func<IEventSource>? events = null, string? defaultDirectory = null, Func<SafetyServices>? services = null)
    {
        string? target = null;
        var force = false;
        var days = EventAnalyzer.DefaultDays;
        var withEvents = true;
        int? actionDays = null;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg.Equals("--force", StringComparison.OrdinalIgnoreCase))
            {
                force = true;
            }
            else if (arg.Equals("--no-events", StringComparison.OrdinalIgnoreCase))
            {
                withEvents = false;
            }
            else if (arg.Equals("--days", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Count || !DaysOption.TryParse(args[i + 1], out days))
                {
                    error.WriteLine(Text.Get(TextKeys.CliEventsInvalidDays));
                    return CommandRunner.UsageError;
                }

                i++;
            }
            else if (arg.Equals("--actions", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Count || !DaysOption.TryParse(args[i + 1], out var actionCount))
                {
                    error.WriteLine(Text.Get(TextKeys.CliReportActionsInvalid));
                    return CommandRunner.UsageError;
                }

                actionDays = actionCount;
                i++;
            }
            else if (arg.Equals("--output", StringComparison.OrdinalIgnoreCase) || arg.Equals("-o", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Count)
                {
                    error.WriteLine(Text.Get(TextKeys.CliReportNeedsFile));
                    return CommandRunner.UsageError;
                }

                target = args[++i];
            }
            else
            {
                error.WriteLine(Text.Format(TextKeys.CliUnknownOption, arg));
                return CommandRunner.UsageError;
            }
        }

        var overview = OverviewCommand.Collect(output, error, source);
        if (overview is null)
        {
            return CommandRunner.Failure;
        }

        var diagnosis = withEvents && events is not null ? EventsCommand.Collect(days, output, error, events) : null;

        var path = Path.GetFullPath(target ?? Path.Combine(defaultDirectory ?? ReportFiles.DefaultDirectory, ReportFiles.SuggestedName(overview)));
        if (File.Exists(path) && !force)
        {
            error.WriteLine(Text.Format(TextKeys.CliReportExists, path));
            return CommandRunner.Failure;
        }

        try
        {
            var actions = actionDays is { } n
                ? ActionHistory.Load((services ?? (() => SafetyServices.CreateDefault()))().Log, n, DateTimeOffset.Now)
                : null;
            ReportFiles.Save(HtmlReport.Render(overview, events: diagnosis, actions: actions), path, overwrite: force);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error.WriteLine(Text.Format(TextKeys.CliReportFailed, ex.Message));
            return CommandRunner.Failure;
        }

        output.WriteLine(Text.Format(TextKeys.ReportFileSaved, path));
        return CommandRunner.Success;
    }
}
