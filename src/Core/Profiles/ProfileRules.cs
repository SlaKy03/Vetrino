namespace Vetrino.Core.Profiles;

/// <summary>Small rules about profile identifiers and the times Windows stores.</summary>
public static class ProfileRules
{
    /// <summary>System, Local Service and Network Service: the profiles Windows uses for its own services.</summary>
    public static bool IsServiceSid(string sid) =>
        sid.Equals("S-1-5-18", StringComparison.OrdinalIgnoreCase)
        || sid.Equals("S-1-5-19", StringComparison.OrdinalIgnoreCase)
        || sid.Equals("S-1-5-20", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Accounts Windows creates itself and that are never offered for deletion: Administrator (also when renamed,
    /// its identifier ends in -500), Guest (-501), DefaultAccount (-503), WDAGUtilityAccount (-504), and the
    /// DefaultUser and DefaultUser0 profiles made during setup. The names are checked on the account and on the
    /// folder, because a name that cannot be translated leaves only the folder.
    /// </summary>
    public static bool IsBuiltIn(string sid, string account, string path)
    {
        var dash = sid.LastIndexOf('-');
        var rid = dash >= 0 ? sid[(dash + 1)..] : string.Empty;
        if (rid is "500" or "501" or "503" or "504")
        {
            return true;
        }

        return BuiltInNames.Contains(LastPart(account)) || BuiltInNames.Contains(LastPart(path));
    }

    private static readonly HashSet<string> BuiltInNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Administrator", "Guest", "DefaultAccount", "WDAGUtilityAccount", "DefaultUser", "DefaultUser0", "Default",
    };

    // The user name of DOMAIN\name, or the last folder of a path.
    private static string LastPart(string value)
    {
        var trimmed = value.Trim().TrimEnd('\\', '/');
        var cut = trimmed.LastIndexOfAny(['\\', '/']);
        return cut >= 0 ? trimmed[(cut + 1)..] : trimmed;
    }

    /// <summary>Windows renames a profile key to <c>&lt;sid&gt;.bak</c> when it signs a user in with a temporary profile.</summary>
    public static bool IsLeftoverSid(string sid) => sid.EndsWith(".bak", StringComparison.OrdinalIgnoreCase);

    /// <summary>Combines the two 32-bit halves Windows stores (a FILETIME) into a local time; <c>null</c> when it is not set.</summary>
    public static DateTime? FromFileTime(uint high, uint low)
    {
        var ticks = ((long)high << 32) | low;
        if (ticks <= 0)
        {
            return null;
        }

        try
        {
            return DateTime.FromFileTimeUtc(ticks).ToLocalTime();
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>The later of two times, ignoring the ones that are not set.</summary>
    public static DateTime? Latest(DateTime? a, DateTime? b) =>
        a is null ? b : b is null ? a : a >= b ? a : b;
}
