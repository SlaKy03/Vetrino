using Vetrino.Core.Localization;
using Vetrino.Core.Printers;
using Vetrino.Core.Repairs.Services;
using Vetrino.Core.Safety;

namespace Vetrino.Cli;

/// <summary>
/// <c>printers [clear &lt;name&gt;... | --all | restart] [--apply]</c>: lists the printers and the documents waiting for
/// them, empties queues or restarts the print spooler. Without an action it only reads. Simulation by default;
/// <c>--apply</c> shows the plan, asks for confirmation and then runs it.
/// </summary>
internal static class PrintersCommand
{
    private const string AllOption = "--all";

    public static int Run(
        IReadOnlyList<string> args,
        TextReader input,
        TextWriter output,
        TextWriter error,
        Func<SafetyServices> services,
        Func<SafetyServices, PrinterPlanner> planner)
    {
        var apply = false;
        var all = false;
        string? action = null;
        var names = new List<string>();
        foreach (var arg in args)
        {
            if (arg.Equals(DeleteCommand.ApplyOption, StringComparison.OrdinalIgnoreCase))
            {
                apply = true;
            }
            else if (arg.Equals(AllOption, StringComparison.OrdinalIgnoreCase))
            {
                all = true;
            }
            else if (arg.StartsWith('-'))
            {
                error.WriteLine(Text.Format(TextKeys.CliUnknownOption, arg));
                return CommandRunner.UsageError;
            }
            else if (action is null)
            {
                action = arg.ToLowerInvariant();
            }
            else
            {
                names.Add(arg);
            }
        }

        var safety = services();
        var printers = planner(safety);

        if (action is null)
        {
            if (apply || all)
            {
                error.WriteLine(Text.Get(TextKeys.CliPrintersHint));
                return CommandRunner.UsageError;
            }

            WriteScan(output, printers.Scan());
            return CommandRunner.Success;
        }

        ActionPlan plan;
        switch (action)
        {
            case "restart" when names.Count == 0 && !all:
                plan = printers.RestartSpooler();
                break;

            case "clear":
                if (!all && names.Count == 0)
                {
                    error.WriteLine(Text.Get(TextKeys.CliPrintersNoName));
                    return CommandRunner.UsageError;
                }

                List<string> chosen = all
                    ? [.. (printers.Scan().Printers ?? []).Where(p => p.Jobs.Count > 0).Select(p => p.Name), .. names]
                    : names;
                plan = printers.ClearQueues(chosen);
                break;

            default:
                error.WriteLine(Text.Get(TextKeys.CliPrintersHint));
                return CommandRunner.UsageError;
        }

        var report = safety.CreateRunner(new ConsolePrompt(input, output))
            .Run(plan, apply ? ExecutionMode.Apply : ExecutionMode.Simulate);

        PlanWriter.WriteRun(output, plan, report);
        output.WriteLine(Text.Format(TextKeys.CliLogLocation, safety.Log.FileFor(DateTimeOffset.Now)));
        return report.HasFailures ? CommandRunner.Failure : CommandRunner.Success;
    }

    private static void WriteScan(TextWriter output, PrintersScan scan)
    {
        output.WriteLine(Text.Format(TextKeys.CliPrintersSpooler, SpoolerText(scan.Spooler)));
        if (scan.Printers is null)
        {
            output.WriteLine(Text.Get(TextKeys.PrintersUnreadable));
            return;
        }

        if (scan.Printers.Count == 0)
        {
            output.WriteLine(Text.Get(TextKeys.PrintersEmpty));
            return;
        }

        output.WriteLine();
        foreach (var printer in scan.Printers)
        {
            var star = printer.IsDefault ? $" [{Text.Get(TextKeys.PrintersDefault)}]" : string.Empty;
            output.WriteLine($"  {printer.Name}{star}: {PrinterText.State(printer.State)}, {PrinterText.Jobs(printer)}");
            foreach (var job in printer.Jobs)
            {
                output.WriteLine($"      {Text.Format(TextKeys.PrintersJobLine, job.Document, job.Owner)}");
            }
        }

        output.WriteLine();
        output.WriteLine(Text.Format(TextKeys.PrintersSummary, scan.Printers.Count, scan.TotalJobs));
        output.WriteLine(Text.Get(TextKeys.CliPrintersHint));
    }

    private static string SpoolerText(ServiceStatus? status) => PrinterText.Spooler(status);
}
