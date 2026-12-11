using Vetrino.Core.Localization;
using Vetrino.Core.Updates;

namespace Vetrino.Cli;

/// <summary>
/// <c>updates [--history &lt;n&gt;]</c>: the updates Windows Update has found and its recent history, read through
/// the Windows Update Agent. Read-only: nothing is downloaded, installed or hidden.
/// </summary>
internal static class UpdatesCommand
{
    private const int MaxHistory = 200;

    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error, Func<IUpdateSource> source)
    {
        var history = UpdateCollector.DefaultHistory;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i].Equals("--history", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Count
                    || !int.TryParse(args[i + 1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out history)
                    || history is < 1 or > MaxHistory)
                {
                    error.WriteLine(Text.Get(TextKeys.CliUpdatesInvalidCount));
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

        output.WriteLine(Text.Get(TextKeys.CliUpdatesChecking));
        output.WriteLine();
        var snapshot = UpdateCollector.Collect(source(), history);
        SectionPrinter.Print(output, new UpdatesViewBuilder().Build(snapshot));
        return CommandRunner.Success;
    }
}
