using Vetrino.Core.Events;
using Vetrino.Core.Localization;

namespace Vetrino.Cli;

/// <summary><c>events [--days &lt;n&gt;]</c>: explains what the Windows event logs show. Read-only.</summary>
internal static class EventsCommand
{
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error, Func<IEventSource> source)
    {
        var days = EventAnalyzer.DefaultDays;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i].Equals("--days", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Count || !DaysOption.TryParse(args[i + 1], out days))
                {
                    error.WriteLine(Text.Get(TextKeys.CliEventsInvalidDays));
                    return CommandRunner.UsageError;
                }

                i++;
            }
            else
            {
                error.WriteLine(Text.Format(TextKeys.CliUnknownOption, args[i]));
                return CommandRunner.UsageError;
            }
        }

        var diagnosis = Collect(days, output, error, source);
        if (diagnosis is null)
        {
            return CommandRunner.Failure;
        }

        SectionPrinter.Print(output, new EventsViewBuilder().Build(diagnosis));
        return CommandRunner.Success;
    }

    /// <summary>Reads the logs, or writes why it could not. Shared with the <c>report</c> command.</summary>
    internal static EventDiagnosis? Collect(int days, TextWriter output, TextWriter error, Func<IEventSource> source)
    {
        IEventSource eventSource;
        try
        {
            eventSource = source();
        }
        catch (PlatformNotSupportedException)
        {
            error.WriteLine(Text.Get(TextKeys.CliNotWindows));
            return null;
        }

        output.WriteLine(Text.Format(TextKeys.CliEventsExamining, days));
        output.WriteLine();
        return EventAnalyzer.Collect(eventSource, days);
    }
}
