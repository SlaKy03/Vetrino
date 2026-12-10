using System.Globalization;
using Vetrino.Core.Localization;
using Vetrino.Core.Programs;
using Vetrino.Core.Safety;

namespace Vetrino.Cli;

/// <summary>
/// <c>programs [uninstall &lt;id&gt; [--apply]]</c>: installed programs. Without a verb it lists them with their
/// ids. <c>uninstall</c> is a simulation by default; <c>--apply</c> shows the plan, asks for confirmation and
/// runs the program's own uninstaller, one program at a time.
/// </summary>
internal static class ProgramsCommand
{
    public static int Run(
        IReadOnlyList<string> args,
        TextReader input,
        TextWriter output,
        TextWriter error,
        Func<SafetyServices> services,
        Func<ProgramPlanner> planner)
    {
        var apply = false;
        var uninstall = false;
        var ids = new List<string>();
        foreach (var arg in args)
        {
            if (arg.Equals(DeleteCommand.ApplyOption, StringComparison.OrdinalIgnoreCase))
            {
                apply = true;
            }
            else if (arg.StartsWith('-') || (!uninstall && !arg.Equals("uninstall", StringComparison.OrdinalIgnoreCase)))
            {
                error.WriteLine(Text.Format(TextKeys.CliUnknownOption, arg));
                return CommandRunner.UsageError;
            }
            else if (!uninstall)
            {
                uninstall = true;
            }
            else
            {
                ids.Add(arg);
            }
        }

        if (!uninstall)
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
            error.WriteLine(Text.Get(TextKeys.CliProgramsMissingId));
            return CommandRunner.UsageError;
        }

        if (ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
        {
            error.WriteLine(Text.Get(TextKeys.CliProgramsOneAtATime));
            return CommandRunner.UsageError;
        }

        var programs = planner();
        if (programs.Read().Find(ids[0]) is not { } program)
        {
            error.WriteLine(Text.Format(TextKeys.CliProgramsUnknownId, ids[0]));
            return CommandRunner.UsageError;
        }

        var safety = services();
        var plan = programs.PlanUninstall(program);
        var report = safety.CreateRunner(new ConsolePrompt(input, output))
            .Run(plan, apply ? ExecutionMode.Apply : ExecutionMode.Simulate);

        PlanWriter.WriteRun(output, plan, report);
        var failed = report.HasFailures;

        // Only after a real removal: the folders it left behind, through the safe deleter, with their own
        // plan and confirmation.
        if (apply && report.Count(ChangeOutcome.Applied) == 1 && programs.FindLeftovers(program) is { Count: > 0 } leftovers)
        {
            output.WriteLine(Text.Get(TextKeys.CliProgramsLeftoversFound));
            var cleanup = programs.PlanLeftovers(program, leftovers, safety.Deleter);
            var cleaned = safety.CreateRunner(new ConsolePrompt(input, output)).Run(cleanup, ExecutionMode.Apply);
            PlanWriter.WriteRun(output, cleanup, cleaned);
            failed |= cleaned.HasFailures;
        }

        output.WriteLine(Text.Format(TextKeys.CliLogLocation, safety.Log.FileFor(DateTimeOffset.Now)));
        return failed ? CommandRunner.Failure : CommandRunner.Success;
    }

    private static void WriteList(TextWriter output, ProgramList list, bool administrator)
    {
        var programs = list.Programs.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        output.WriteLine($"{Text.Get(TextKeys.ProgramsTitle)} ({programs.Count})");
        output.WriteLine();

        foreach (var program in programs)
        {
            output.WriteLine($"  {program.Name}{(program.Version.Length > 0 ? "  " + program.Version : string.Empty)}");
            var facts = new List<string>();
            if (program.Publisher.Length > 0)
            {
                facts.Add(program.Publisher);
            }

            if (program.InstallDate is { } date)
            {
                facts.Add(Text.Format(TextKeys.ProgramsInstalledOn, date.ToString("d", CultureInfo.CurrentCulture)));
            }

            if (ProgramNotes.Size(program.SizeKilobytes, CultureInfo.CurrentCulture) is { Length: > 0 } size)
            {
                facts.Add(size);
            }

            if (facts.Count > 0)
            {
                output.WriteLine("      " + string.Join(", ", facts));
            }

            output.WriteLine($"      id: {program.Id}");
            foreach (var note in ProgramNotes.For(program))
            {
                output.WriteLine($"      ! {note}");
            }
        }

        if (programs.Count > 0)
        {
            output.WriteLine();
        }

        foreach (var problem in list.Problems)
        {
            output.WriteLine("[!] " + problem);
        }

        if (list.Problems.Count > 0)
        {
            output.WriteLine();
        }

        if (programs.Count == 0)
        {
            output.WriteLine(Text.Get(TextKeys.ProgramsNone));
            return;
        }

        if (!administrator && programs.Any(p => p.IsMachineWide))
        {
            output.WriteLine(Text.Get(TextKeys.ProgramsNeedsAdmin));
        }

        output.WriteLine(Text.Get(TextKeys.CliProgramsHint));
    }
}
