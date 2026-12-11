using Vetrino.Core.Localization;
using Vetrino.Core.Safety;

namespace Vetrino.Cli;

/// <summary>
/// Shows the plan in the console. Confirmation needs the confirmation word typed
/// in full: pressing Enter alone or anything else cancels.
/// </summary>
internal sealed class ConsolePrompt(TextReader input, TextWriter output) : IConfirmationPrompt
{
    public bool Confirm(string title, IReadOnlyList<PlannedChange> changes)
    {
        PlanWriter.Write(output, title, changes);

        var answer = Text.Get(TextKeys.SafetyConfirmAnswer);
        output.Write(Text.Format(TextKeys.SafetyConfirmQuestion, answer) + " ");
        output.Flush();

        var typed = input.ReadLine()?.Trim();
        return string.Equals(typed, answer, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Writes a plan and the results of a run as plain text.</summary>
internal static class PlanWriter
{
    public static void Write(TextWriter output, string title, IReadOnlyList<PlannedChange> changes)
    {
        output.WriteLine(title);
        output.WriteLine();

        var ready = changes.Where(c => c.Check.IsReady).ToList();
        if (ready.Count > 0)
        {
            output.WriteLine(Text.Get(TextKeys.SafetyConfirmChanges));
            foreach (var (change, _) in ready)
            {
                output.WriteLine($"  - {SafetyText.DescribeLine(change)}");
            }

            output.WriteLine();
        }

        var warnings = SafetyText.Warnings(changes);
        if (warnings.Count > 0)
        {
            output.WriteLine(Text.Get(TextKeys.ConfirmIrreversibleTitle) + ":");
            foreach (var warning in warnings)
            {
                output.WriteLine($"  {warning}");
            }

            output.WriteLine();
        }

        var skipped = changes.Where(c => !c.Check.IsReady).ToList();
        if (skipped.Count > 0)
        {
            output.WriteLine(Text.Get(TextKeys.SafetyConfirmSkipped));
            foreach (var (change, check) in skipped)
            {
                output.WriteLine($"  - {change.Target}: {SafetyText.Describe(check.SkipOutcome!.Value)}. {check.Reason}");
            }

            output.WriteLine();
        }
    }

    /// <summary>
    /// What a command prints after a run: the plan and the simulation notice, the cancellation, or the
    /// results and their summary. Shared by every command that changes something.
    /// </summary>
    public static void WriteRun(TextWriter output, ActionPlan plan, RunReport report)
    {
        if (report.Mode == ExecutionMode.Simulate)
        {
            Write(output, plan.Title, plan.Preview());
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
            WriteResults(output, report);
            output.WriteLine(Text.Format(
                TextKeys.CliSummary,
                report.Count(ChangeOutcome.Applied),
                report.Count(ChangeOutcome.Blocked) + report.Count(ChangeOutcome.NotFound),
                report.Count(ChangeOutcome.Failed)));
        }
    }

    public static void WriteResults(TextWriter output, RunReport report)
    {
        foreach (var result in report.Results)
        {
            var detail = string.IsNullOrWhiteSpace(result.Detail) ? string.Empty : $" ({result.Detail})";
            output.WriteLine($"  [{SafetyText.Describe(result.Outcome)}] {SafetyText.Describe(result.Kind)}: {result.Target}{detail}");
        }

        output.WriteLine();
    }
}
