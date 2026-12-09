using System.Text.RegularExpressions;

namespace Vetrino.Core.Repairs.Cbs;

/// <summary>
/// Reads the lines that the System File Checker writes in <c>CBS.log</c>. They are tagged <c>[SR]</c>:
/// "Cannot repair member file" names a file that stays corrupted, "Repairing corrupted file" one that was fixed.
/// The parser is pure so it is tested with sample lines.
/// </summary>
public static partial class CbsLogParser
{
    private const string CannotRepair = "[SR] Cannot repair member file";
    private const string Repairing = "[SR] Repairing corrupted file";

    [GeneratedRegex("\"([^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex Quoted();

    public static CbsSummary Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var repaired = new List<string>();
        var notRepaired = new List<string>();

        foreach (var line in lines)
        {
            if (line.Contains(CannotRepair, StringComparison.Ordinal))
            {
                // The name is the first quoted text: ...member file [l:24{12}]"ntdll.dll" of Microsoft-Windows-...
                AddUnique(notRepaired, Quoted().Match(line, line.IndexOf(CannotRepair, StringComparison.Ordinal)));
            }
            else if (line.Contains(Repairing, StringComparison.Ordinal))
            {
                // The name is the last quoted text: ...file [..]"\??\C:\Windows\system32"\"ntdll.dll" from store
                var matches = Quoted().Matches(line);
                if (matches.Count > 0)
                {
                    AddUnique(repaired, matches[^1]);
                }
            }
        }

        // A file that was repaired in the end is not a problem any more.
        notRepaired.RemoveAll(n => repaired.Contains(n, StringComparer.OrdinalIgnoreCase));
        return new CbsSummary(repaired, notRepaired);
    }

    private static void AddUnique(List<string> names, Match match)
    {
        if (!match.Success)
        {
            return;
        }

        var name = match.Groups[1].Value.Trim();
        if (name.Length > 0 && !names.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            names.Add(name);
        }
    }
}
