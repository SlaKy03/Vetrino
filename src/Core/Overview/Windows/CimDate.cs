using System.Globalization;

namespace Vetrino.Core.Overview.Windows;

/// <summary>Reads WMI date text such as <c>20230115000000.000000+060</c>.</summary>
internal static class CimDate
{
    public static DateTimeOffset? TryParse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length < 14)
        {
            return null;
        }

        if (!DateTime.TryParseExact(text[..14], "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            return null;
        }

        var offset = TimeSpan.Zero;
        if (text.Length >= 25 && (text[21] == '+' || text[21] == '-')
            && int.TryParse(text.AsSpan(22, 3), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes))
        {
            offset = TimeSpan.FromMinutes(text[21] == '-' ? -minutes : minutes);
        }

        return new DateTimeOffset(local, offset);
    }
}
