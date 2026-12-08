using Vetrino.Core.Localization;
using Vetrino.Core.Safety;

namespace Vetrino.Cli;

/// <summary>
/// <c>delete &lt;target&gt;... [--apply]</c>: safe deletion of files, folders and
/// registry keys. Simulation by default; <c>--apply</c> asks for confirmation.
/// </summary>
internal static class DeleteCommand
{
    internal const string ApplyOption = "--apply";

    public static int Run(IReadOnlyList<string> args, TextReader input, TextWriter output, TextWriter error, Func<SafetyServices> services)
    {
        var apply = args.Any(a => a.Equals(ApplyOption, StringComparison.OrdinalIgnoreCase));
        var targets = args.Where(a => !a.Equals(ApplyOption, StringComparison.OrdinalIgnoreCase)).ToList();
        if (targets.Count == 0)
        {
            error.WriteLine(Text.Get(TextKeys.CliDeleteMissingTarget));
            return CommandRunner.UsageError;
        }

        var safety = services();
        var plan = safety.Deleter.Plan(Text.Get(TextKeys.CliDeleteTitle), targets);
        var report = safety.CreateRunner(new ConsolePrompt(input, output))
            .Run(plan, apply ? ExecutionMode.Apply : ExecutionMode.Simulate);

        if (!apply)
        {
            PlanWriter.Write(output, plan.Title, plan.Preview());
            output.WriteLine(Text.Get(TextKeys.CliSimulationNotice));
        }
        else if (report.WasCancelled)
        {
            output.WriteLine();
            output.WriteLine(Text.Get(TextKeys.CliCancelled));
        }
        else
        {
            output.WriteLine();
            PlanWriter.WriteResults(output, report);
            output.WriteLine(Text.Format(
                TextKeys.CliSummary,
                report.Count(ChangeOutcome.Applied),
                report.Count(ChangeOutcome.Blocked) + report.Count(ChangeOutcome.NotFound),
                report.Count(ChangeOutcome.Failed)));
        }

        output.WriteLine(Text.Format(TextKeys.CliLogLocation, safety.Log.FileFor(DateTimeOffset.Now)));
        return report.HasFailures ? CommandRunner.Failure : CommandRunner.Success;
    }
}
