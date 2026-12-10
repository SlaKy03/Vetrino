using Vetrino.Core.Localization;
using Vetrino.Core.Safety;
using Vetrino.Core.Startup;

namespace Vetrino.Cli;

/// <summary>
/// <c>startup [disable|enable &lt;id&gt;... [--apply]]</c>: programs that start with Windows and scheduled
/// tasks that are not part of Windows. Without a verb it lists them with their ids. Turning items off or
/// on is a simulation by default; <c>--apply</c> shows the plan, asks for confirmation and then runs it.
/// </summary>
internal static class StartupCommand
{
    public static int Run(
        IReadOnlyList<string> args,
        TextReader input,
        TextWriter output,
        TextWriter error,
        Func<SafetyServices> services,
        Func<StartupPlanner> planner)
    {
        var apply = false;
        string? verb = null;
        var ids = new List<string>();
        foreach (var arg in args)
        {
            if (arg.Equals(DeleteCommand.ApplyOption, StringComparison.OrdinalIgnoreCase))
            {
                apply = true;
            }
            else if (arg.StartsWith('-') || (verb is null && !IsVerb(arg)))
            {
                error.WriteLine(Text.Format(TextKeys.CliUnknownOption, arg));
                return CommandRunner.UsageError;
            }
            else if (verb is null)
            {
                verb = arg.ToLowerInvariant();
            }
            else
            {
                ids.Add(arg);
            }
        }

        if (verb is null)
        {
            if (apply)
            {
                error.WriteLine(Text.Format(TextKeys.CliUnknownOption, DeleteCommand.ApplyOption));
                return CommandRunner.UsageError;
            }

            var reader = planner();
            WriteList(output, reader.Read(), reader.IsAdministrator);
            return CommandRunner.Success;
        }

        if (ids.Count == 0)
        {
            error.WriteLine(Text.Get(TextKeys.CliStartupMissingId));
            return CommandRunner.UsageError;
        }

        // Every id is checked before anything runs: a typo never leaves half of the list changed.
        var startup = planner();
        var list = startup.Read();
        var entries = new List<StartupEntry>();
        foreach (var id in ids.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (list.Find(id) is not { } entry)
            {
                error.WriteLine(Text.Format(TextKeys.CliStartupUnknownId, id));
                return CommandRunner.UsageError;
            }

            entries.Add(entry);
        }

        var safety = services();
        var plan = startup.Plan(entries, enable: verb == "enable");
        var report = safety.CreateRunner(new ConsolePrompt(input, output))
            .Run(plan, apply ? ExecutionMode.Apply : ExecutionMode.Simulate);

        PlanWriter.WriteRun(output, plan, report);
        output.WriteLine(Text.Format(TextKeys.CliLogLocation, safety.Log.FileFor(DateTimeOffset.Now)));
        return report.HasFailures ? CommandRunner.Failure : CommandRunner.Success;
    }

    private static bool IsVerb(string arg) =>
        arg.Equals("disable", StringComparison.OrdinalIgnoreCase) || arg.Equals("enable", StringComparison.OrdinalIgnoreCase);

    private static void WriteList(TextWriter output, StartupList list, bool administrator)
    {
        output.WriteLine(Text.Get(TextKeys.StartupTitle));
        output.WriteLine();

        var programs = list.Entries.Where(e => !e.IsTask).ToList();
        var tasks = list.Entries.Where(e => e.IsTask).ToList();
        WriteGroup(output, Text.Get(TextKeys.StartupGroupPrograms), programs);
        WriteGroup(output, Text.Get(TextKeys.StartupGroupTasks), tasks);

        foreach (var problem in list.Problems)
        {
            output.WriteLine("[!] " + problem);
        }

        if (list.Problems.Count > 0)
        {
            output.WriteLine();
        }

        if (list.Entries.Count == 0)
        {
            output.WriteLine(Text.Get(TextKeys.StartupNone));
            return;
        }

        if (!administrator && list.Entries.Any(e => e.NeedsAdministrator))
        {
            output.WriteLine(Text.Get(TextKeys.StartupNeedsAdmin));
        }

        output.WriteLine(Text.Get(TextKeys.CliStartupHint));
    }

    private static void WriteGroup(TextWriter output, string title, List<StartupEntry> entries)
    {
        if (entries.Count == 0)
        {
            return;
        }

        output.WriteLine($"{title} ({entries.Count})");
        foreach (var entry in entries.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var state = Text.Get(entry.IsEnabled ? TextKeys.StartupStateEnabled : TextKeys.StartupStateDisabled);
            output.WriteLine($"  [{state}] {entry.Name}");
            output.WriteLine($"        id: {entry.Id}");
            output.WriteLine($"        {(entry.Command.Length > 0 ? entry.Command : Text.Get(TextKeys.StartupNoCommand))}");
            output.WriteLine($"        {entry.Location}");
            foreach (var note in StartupNotes.For(entry))
            {
                output.WriteLine($"        ! {note}");
            }
        }

        output.WriteLine();
    }
}
