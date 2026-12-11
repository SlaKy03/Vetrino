using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Cli;

/// <summary>
/// <c>repair [&lt;name&gt; [--apply]]</c>: basic Windows repairs. Without a name it lists them.
/// Simulation by default; <c>--apply</c> shows the plan, asks for confirmation and then runs it.
/// </summary>
internal static class RepairCommand
{
    public static int Run(
        IReadOnlyList<string> args,
        TextReader input,
        TextWriter output,
        TextWriter error,
        Func<SafetyServices> services,
        Func<SafetyServices, RepairPlanner> planner)
    {
        var apply = false;
        string? name = null;
        foreach (var arg in args)
        {
            if (arg.Equals(DeleteCommand.ApplyOption, StringComparison.OrdinalIgnoreCase))
            {
                apply = true;
            }
            else if (arg.StartsWith('-') || name is not null)
            {
                error.WriteLine(Text.Format(TextKeys.CliUnknownOption, arg));
                return CommandRunner.UsageError;
            }
            else
            {
                name = arg;
            }
        }

        if (name is null)
        {
            WriteList(output);
            return CommandRunner.Success;
        }

        if (RepairCatalog.Find(name) is not { } info)
        {
            error.WriteLine(Text.Format(TextKeys.CliRepairUnknown, name));
            return CommandRunner.UsageError;
        }

        WriteDescription(output, info);

        // Ctrl+C ends the tool that is running and lets the outcome reach the log, instead of leaving the tool alone.
        using var stop = new CancellationTokenSource();
        void OnBreak(object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true;
            stop.Cancel();
        }

        Console.CancelKeyPress += OnBreak;
        try
        {
            return Run(info, apply, input, output, services(), planner, stop.Token);
        }
        finally
        {
            Console.CancelKeyPress -= OnBreak;
        }
    }

    private static int Run(
        RepairInfo info,
        bool apply,
        TextReader input,
        TextWriter output,
        SafetyServices safety,
        Func<SafetyServices, RepairPlanner> planner,
        CancellationToken stop)
    {
        var shownHeader = false;
        void Show(string line)
        {
            if (!shownHeader)
            {
                shownHeader = true;
                output.WriteLine(Text.Get(TextKeys.CliRepairOutput));
            }

            output.WriteLine("    " + line);
        }

        var plan = planner(safety).Plan(info.Id, new RepairRun(Show, stop));

        var report = safety.CreateRunner(new ConsolePrompt(input, output))
            .Run(plan, apply ? ExecutionMode.Apply : ExecutionMode.Simulate);

        PlanWriter.WriteRun(output, plan, report);
        if (apply && info.NeedsRestart && report.Count(ChangeOutcome.Applied) > 0)
        {
            output.WriteLine(Text.Get(TextKeys.RepairRestartNeeded));
        }

        output.WriteLine(Text.Format(TextKeys.CliLogLocation, safety.Log.FileFor(DateTimeOffset.Now)));
        return report.HasFailures ? CommandRunner.Failure : CommandRunner.Success;
    }

    private static void WriteList(TextWriter output)
    {
        output.WriteLine(Text.Get(TextKeys.CliRepairList));
        foreach (var info in RepairCatalog.All)
        {
            output.WriteLine($"  {info.CliName,-9}{info.Title}");
        }
    }

    // What the repair does and what to watch out for, shown before the plan so the warning is read before the question.
    private static void WriteDescription(TextWriter output, RepairInfo info)
    {
        output.WriteLine(info.Description);
        if (info.Warning is { } warning)
        {
            output.WriteLine("  ! " + warning);
        }

        if (info.IsSlow)
        {
            output.WriteLine("  " + Text.Get(TextKeys.RepairSlow));
        }

        output.WriteLine();
    }
}
