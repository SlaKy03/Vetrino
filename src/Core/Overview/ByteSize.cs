using System.Globalization;

namespace Vetrino.Core.Overview;

/// <summary>Sizes as Windows shows them: powers of 1024, labelled KB, MB, GB.</summary>
public static class ByteSize
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB", "PB"];

    public static string Format(long bytes, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;

        var value = (double)Math.Max(bytes, 0);
        var unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0
            ? string.Create(culture, $"{value:0} {Units[unit]}")
            : string.Create(culture, $"{value:0.#} {Units[unit]}");
    }
}
