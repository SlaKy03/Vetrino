using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Profiles;

namespace Vetrino.Cli;

/// <summary>
/// <c>profiles</c>: the Windows user profiles with the size of each folder and when it was last used.
/// Read-only: it takes no options and never changes or deletes anything.
/// </summary>
internal static class ProfilesCommand
{
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error, Func<ProfileReader> reader)
    {
        if (args.Count > 0)
        {
            error.WriteLine(Text.Format(TextKeys.CliUnknownOption, args[0]));
            return CommandRunner.UsageError;
        }

        var source = reader();
        var list = source.Read();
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

        if (!source.IsAdministrator && rows.Count > 0)
        {
            output.WriteLine();
            output.WriteLine(Text.Get(TextKeys.ProfilesNeedsAdmin));
        }

        return CommandRunner.Success;
    }
}
