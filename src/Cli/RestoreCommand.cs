using System.Globalization;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;

namespace Vetrino.Cli;

/// <summary>
/// <c>restore [number... [--apply]]</c>: lists the files and folders deleted with a zip backup in the last
/// <see cref="Days"/> days, newest first and numbered; with numbers, puts those back where they were. Simulation by
/// default; <c>--apply</c> asks for confirmation. Nothing is ever overwritten.
/// </summary>
internal static class RestoreCommand
{
    internal const int Days = 30;

    public static int Run(IReadOnlyList<string> args, TextReader input, TextWriter output, TextWriter error, Func<SafetyServices> services)
    {
        var apply = args.Any(a => a.Equals(DeleteCommand.ApplyOption, StringComparison.OrdinalIgnoreCase));
        var numbers = args.Where(a => !a.Equals(DeleteCommand.ApplyOption, StringComparison.OrdinalIgnoreCase)).ToList();

        var safety = services();
        var items = RestorableItem.FromLog(ActionHistory.LoadEntries(safety.Log, Days, DateTimeOffset.Now), safety.Backups.Directory);
        if (numbers.Count == 0)
        {
            return List(items, output);
        }

        var chosen = new List<RestorableItem>();
        foreach (var number in numbers)
        {
            if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 1 || n > items.Count)
            {
                error.WriteLine(Text.Format(TextKeys.CliRestoreBadNumber, number));
                return CommandRunner.UsageError;
            }

            chosen.Add(items[n - 1]);
        }

        var plan = new ActionPlan(Text.Get(TextKeys.CliRestoreTitle), chosen.Select(i => safety.Deleter.Restore(i.ZipPath, i.Target)));
        var report = safety.CreateRunner(new ConsolePrompt(input, output))
            .Run(plan, apply ? ExecutionMode.Apply : ExecutionMode.Simulate);

        PlanWriter.WriteRun(output, plan, report);
        output.WriteLine(Text.Format(TextKeys.CliLogLocation, safety.Log.FileFor(DateTimeOffset.Now)));
        return report.HasFailures ? CommandRunner.Failure : CommandRunner.Success;
    }

    private static int List(IReadOnlyList<RestorableItem> items, TextWriter output)
    {
        if (items.Count == 0)
        {
            output.WriteLine(Text.Format(TextKeys.CliRestoreNone, Days));
            return CommandRunner.Success;
        }

        output.WriteLine(Text.Format(TextKeys.CliRestoreHeader, Days));
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var gone = File.Exists(item.ZipPath) ? string.Empty : $" ({Text.Get(TextKeys.CliRestoreBackupGone)})";
            output.WriteLine(string.Create(
                CultureInfo.CurrentCulture,
                $"{i + 1,4}  {item.Time.ToLocalTime():g}  {item.Target}{gone}"));
        }

        output.WriteLine();
        output.WriteLine(Text.Get(TextKeys.CliRestoreHint));
        return CommandRunner.Success;
    }
}
