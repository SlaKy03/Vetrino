using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Profiles;
using Vetrino.Core.Safety;

namespace Vetrino.Cli;

/// <summary>
/// <c>profiles [delete|repair &lt;id&gt;... [--apply]]</c>: the Windows user profiles with the size of each folder, when
/// it was last used and an id. <c>delete</c> removes profiles through Windows, never the account; <c>repair</c> puts
/// back a profile Windows replaced with a temporary one. Both are a simulation by default, and <c>--apply</c> shows
/// the plan, asks for confirmation and runs it.
/// </summary>
internal static class ProfilesCommand
{
    public static int Run(
        IReadOnlyList<string> args,
        TextReader input,
        TextWriter output,
        TextWriter error,
        Func<SafetyServices> services,
        Func<ProfilePlanner> planner)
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
            WriteList(output, error, reader.Read(), reader.IsAdministrator);
            return CommandRunner.Success;
        }

        if (ids.Count == 0)
        {
            error.WriteLine(Text.Get(TextKeys.CliProfilesMissingId));
            return CommandRunner.UsageError;
        }

        var profiles = planner();
        var list = profiles.Read();
        var chosen = new List<UserProfile>();
        foreach (var id in ids.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (list.Users.FirstOrDefault(p => p.Sid.Equals(id, StringComparison.OrdinalIgnoreCase)) is not { } profile)
            {
                error.WriteLine(Text.Format(TextKeys.CliProfilesUnknownId, id));
                return CommandRunner.UsageError;
            }

            chosen.Add(profile);
        }

        var safety = services();
        var repair = verb == "repair";
        var plan = repair ? profiles.PlanRepair(chosen, safety.Backups) : profiles.PlanDelete(chosen);
        if (apply && !repair)
        {
            output.WriteLine(Text.Get(TextKeys.ProfilesDeleteWarning));
            output.WriteLine();
        }

        var report = safety.CreateRunner(new ConsolePrompt(input, output))
            .Run(plan, apply ? ExecutionMode.Apply : ExecutionMode.Simulate);

        PlanWriter.WriteRun(output, plan, report);
        output.WriteLine(Text.Format(TextKeys.CliLogLocation, safety.Log.FileFor(DateTimeOffset.Now)));
        return report.HasFailures ? CommandRunner.Failure : CommandRunner.Success;
    }

    private static bool IsVerb(string arg) =>
        arg.Equals("delete", StringComparison.OrdinalIgnoreCase) || arg.Equals("repair", StringComparison.OrdinalIgnoreCase);

    private static void WriteList(TextWriter output, TextWriter error, ProfileList list, bool administrator)
    {
        var rows = ProfileRow.Build(list);
        output.WriteLine($"{Text.Get(TextKeys.CliProfilesHeader)} ({rows.Count})");
        output.WriteLine();
        foreach (var row in rows)
        {
            output.WriteLine($"  {row.Account}");
            output.WriteLine($"      {row.Folder}");
            var facts = new List<string>();
            if (row.SizeText.Length > 0)
            {
                facts.Add(row.SizeText);
            }

            facts.Add($"{Text.Get(TextKeys.ProfilesColLastUsed)}: {row.LastUsedText}");
            output.WriteLine("      " + string.Join(", ", facts));
            output.WriteLine($"      id: {row.Profile.Sid}");
            if (row.Status.Length > 0)
            {
                output.WriteLine($"      ! {row.Status}");
            }
        }

        if (rows.Count == 0)
        {
            output.WriteLine(Text.Get(TextKeys.ProfilesNone));
        }
        else
        {
            output.WriteLine();
            output.WriteLine(Text.Format(TextKeys.ProfilesDone, rows.Count, ByteSize.Format(list.TotalBytes)));
        }

        foreach (var problem in list.Problems)
        {
            error.WriteLine(problem);
        }

        if (rows.Any(r => r.Profile.IsLeftover))
        {
            output.WriteLine();
            output.WriteLine(Text.Get(TextKeys.CliProfilesRepairHint));
        }

        if (!administrator && rows.Count > 0)
        {
            output.WriteLine();
            output.WriteLine(Text.Get(TextKeys.ProfilesNeedsAdmin));
        }
    }
}
