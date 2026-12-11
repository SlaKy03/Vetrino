namespace Vetrino.Core.Profiles;

/// <summary>Small rules about profile identifiers and the times Windows stores.</summary>
public static class ProfileRules
{
    /// <summary>System, Local Service and Network Service: the profiles Windows uses for its own services.</summary>
    public static bool IsServiceSid(string sid) =>
        sid.Equals("S-1-5-18", StringComparison.OrdinalIgnoreCase)
        || sid.Equals("S-1-5-19", StringComparison.OrdinalIgnoreCase)
        || sid.Equals("S-1-5-20", StringComparison.OrdinalIgnoreCase);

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
