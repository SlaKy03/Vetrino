using System.Text.RegularExpressions;

namespace Vetrino.Core.Repairs.Cbs;

/// <summary>
/// Reads the lines that the System File Checker writes in <c>CBS.log</c>. They are tagged <c>[SR]</c>:
/// "Cannot repair member file" and "Could not reproject corrupted file" name a file that stays corrupted,
/// "Repairing corrupted file" one that was fixed. Windows versions write the names in double quotes,
/// in single quotes or without quotes, with length tokens such as <c>[l:24{12}]</c> in front: all are accepted.
/// The parser is pure so it is tested with sample lines.
/// </summary>
public static partial class CbsLogParser
{
    private const string CannotRepair = "[SR] Cannot repair member file";
    private const string CouldNotReproject = "[SR] Could not reproject corrupted file";
    private const string Repairing = "[SR] Repairing corrupted file";

    /// <summary>Length tokens that CBS writes before names, for example <c>[l:24{12}]</c> or <c>[ml:520{260},l:94{47}]</c>.</summary>
    [GeneratedRegex(@"\[[^\]]*\]", RegexOptions.CultureInvariant)]
    private static partial Regex LengthTokens();

    public static CbsSummary Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var repaired = new List<string>();
        var notRepaired = new List<string>();

        foreach (var line in lines)
        {
            if (After(line, CannotRepair) is { } member)
            {
                AddUnique(notRepaired, MemberName(member));
            }
            else if (After(line, CouldNotReproject) is { } broken)
            {
                AddUnique(notRepaired, FileName(broken));
            }
            else if (After(line, Repairing) is { } fixedFile)
            {
                AddUnique(repaired, FileName(fixedFile));
            }
        }

        // A file that was repaired in the end is not a problem any more.
        notRepaired.RemoveAll(n => repaired.Contains(n, StringComparer.OrdinalIgnoreCase));
        return new CbsSummary(repaired, notRepaired);
    }

    /// <summary>The name of a component member: <c>[l:24{12}]"ntdll.dll" of Microsoft-Windows-...</c> gives <c>ntdll.dll</c>.</summary>
    internal static string? MemberName(string text)
    {
        var name = LengthTokens().Replace(text, string.Empty).TrimStart();
        var of = name.IndexOf(" of ", StringComparison.Ordinal);
        return LastPart(of >= 0 ? name[..of] : name);
    }

    /// <summary>
    /// The file name of a path: <c>[ml:..]"\??\C:\Windows\inf"\[l:..]"x.inf" from store</c> and
    /// <c>\??\C:\Windows\System32\\x.dll from store</c> both give the last name of the path.
    /// </summary>
    internal static string? FileName(string text)
    {
        var path = LengthTokens().Replace(text, string.Empty);
        foreach (var end in new[] { " from store", ";", " of " })
        {
            var at = path.IndexOf(end, StringComparison.Ordinal);
            if (at >= 0)
            {
                path = path[..at];
            }
        }

        return LastPart(path);
    }

    private static string? After(string line, string marker)
    {
        var at = line.IndexOf(marker, StringComparison.Ordinal);
        return at < 0 ? null : line[(at + marker.Length)..];
    }

    private static string? LastPart(string text)
    {
        var clean = text.Replace("\"", string.Empty, StringComparison.Ordinal).Replace("'", string.Empty, StringComparison.Ordinal).Trim();
        var name = clean.TrimEnd('\\', '/').Split('\\', '/')[^1].Trim();
        return name.Length == 0 || name == "??" ? null : name;
    }

    private static void AddUnique(List<string> names, string? name)
    {
        if (name is not null && !names.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            names.Add(name);
        }
    }
}
