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

        SectionPrinter.Print(output, new OverviewViewBuilder().Build(overview));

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
