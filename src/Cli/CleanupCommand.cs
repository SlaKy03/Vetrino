using Vetrino.Core.Cleanup;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Safety;

namespace Vetrino.Cli;

/// <summary>
/// <c>cleanup [&lt;area&gt;... [--apply]]</c>: frees disk space. Without an area it measures every area and changes
/// nothing. Simulation by default; <c>--apply</c> shows the plan, asks for confirmation and then runs it.
/// </summary>
internal static class CleanupCommand
{
    private const string AllAreas = "all";

    public static int Run(
        IReadOnlyList<string> args,
        TextReader input,
        TextWriter output,
        TextWriter error,
        Func<SafetyServices> services,
        Func<SafetyServices, CleanupPlanner> planner)
    {
        var apply = false;
        var all = false;
        var areas = new List<CleanupArea>();
        foreach (var arg in args)
        {
            if (arg.Equals(DeleteCommand.ApplyOption, StringComparison.OrdinalIgnoreCase))
            {
                apply = true;
            }
            else if (arg.Equals(AllAreas, StringComparison.OrdinalIgnoreCase))
            {
                all = true;
            }
            else if (arg.StartsWith('-'))
            {
                error.WriteLine(Text.Format(TextKeys.CliUnknownOption, arg));
                return CommandRunner.UsageError;
            }
            else if (CleanupCatalog.Find(arg) is { } info)
            {
                areas.Add(info.Area);
            }
            else
            {
                error.WriteLine(Text.Format(TextKeys.CliCleanupUnknown, arg));
                return CommandRunner.UsageError;
            }
        }

        var safety = services();
        var cleanup = planner(safety);

        if (!all && areas.Count == 0)
        {
            if (apply)
            {
                error.WriteLine(Text.Get(TextKeys.CleanupNothingSelected));
                return CommandRunner.UsageError;
            }

            WriteScan(output, cleanup.Scan());
            return CommandRunner.Success;
        }

        // "all" means every area that can be cleaned now; one named on purpose is planned even when it is
        // refused, so the plan says why.
        if (all)
        {
            areas.AddRange(cleanup.Scan().Areas.Where(a => a.CanClean).Select(a => a.Area));
        }

        // A real cleanup is measured before and after, so the console says how much left the chosen areas.
        var before = apply ? cleanup.Scan() : null;
        var plan = cleanup.Plan(areas);
        var report = safety.CreateRunner(new ConsolePrompt(input, output))
            .Run(plan, apply ? ExecutionMode.Apply : ExecutionMode.Simulate);

        PlanWriter.WriteRun(output, plan, report);
        if (before is not null && !report.WasCancelled)
        {
            var removed = CleanupScan.Removed(before, cleanup.Scan(), areas);
            output.WriteLine(Text.Format(TextKeys.CliCleanupRemoved, ByteSize.Format(removed, System.Globalization.CultureInfo.CurrentCulture)));
        }

        output.WriteLine(Text.Format(TextKeys.CliLogLocation, safety.Log.FileFor(DateTimeOffset.Now)));
        return report.HasFailures ? CommandRunner.Failure : CommandRunner.Success;
    }

    private static void WriteScan(TextWriter output, CleanupScan scan)
    {
        output.WriteLine(Text.Get(TextKeys.CliCleanupTitle));
        foreach (var area in scan.Areas)
        {
            var value = area.Problem
                ?? (area.Items == 0
                    ? Text.Get(TextKeys.CleanupNothing)
                    : Text.Format(TextKeys.CleanupItems, ByteSize.Format(area.Bytes, System.Globalization.CultureInfo.CurrentCulture), area.Items.ToString("N0", System.Globalization.CultureInfo.CurrentCulture)));
            var backup = Text.Get(area.Info.KeepsBackup ? TextKeys.CleanupKeepsBackup : TextKeys.CleanupNoBackup);
            output.WriteLine($"  {area.Info.CliName,-9}{area.Info.Title}: {value} ({backup})");
        }

        output.WriteLine();
        output.WriteLine(Text.Format(TextKeys.CleanupFreeable, ByteSize.Format(scan.FreeableBytes, System.Globalization.CultureInfo.CurrentCulture)));
        output.WriteLine(Text.Get(TextKeys.CliCleanupHint));
    }
}
