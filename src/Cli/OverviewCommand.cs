using Vetrino.Core.Localization;
using Vetrino.Core.Overview;

namespace Vetrino.Cli;

/// <summary><c>overview</c>: shows what Vetrino found about this PC. Read-only.</summary>
internal static class OverviewCommand
{
    public static int Run(TextWriter output, TextWriter error, Func<IOverviewSource> source)
    {
        var overview = Collect(output, error, source);
        if (overview is null)
        {
            return CommandRunner.Failure;
        }

        foreach (var section in new OverviewViewBuilder().Build(overview))
        {
            output.WriteLine(section.Title);
            foreach (var row in section.Rows)
            {
                var mark = row.Level switch
                {
                    RowLevel.Good => "[ok]",
                    RowLevel.Warning => "[!] ",
                    _ => "    ",
                };
                output.WriteLine($"  {mark} {row.Label}: {row.Value}");
            }

            output.WriteLine();
        }

        return CommandRunner.Success;
    }

    /// <summary>Reads the PC, or writes why it could not. Shared with the <c>report</c> command.</summary>
    internal static PcOverview? Collect(TextWriter output, TextWriter error, Func<IOverviewSource> source)
    {
        IOverviewSource overviewSource;
        try
        {
            overviewSource = source();
        }
        catch (PlatformNotSupportedException)
        {
            error.WriteLine(Text.Get(TextKeys.CliNotWindows));
            return null;
        }

        output.WriteLine(Text.Get(TextKeys.CliExamining));
        output.WriteLine();
        return OverviewCollector.Collect(overviewSource);
    }
}
