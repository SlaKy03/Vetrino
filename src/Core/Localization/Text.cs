using System.Globalization;
using System.Resources;

namespace Vetrino.Core.Localization;

/// <summary>
/// Reads translated strings from the resource files by stable key.
/// Adding a language only needs a new Resources/Strings.&lt;culture&gt;.resx file.
/// </summary>
public static class Text
{
    private static readonly ResourceManager Resources =
        new("Vetrino.Core.Resources.Strings", typeof(Text).Assembly);

    /// <summary>
    /// Returns the string for <paramref name="key"/> in the given culture
    /// (current UI culture by default). A missing key is shown as "[key]"
    /// so it is visible without crashing the application.
    /// </summary>
    public static string Get(string key, CultureInfo? culture = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return TryGet(key, culture) ?? $"[{key}]";
    }

    /// <summary>Formats the string for <paramref name="key"/> with the given arguments.</summary>
    public static string Format(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), args);

    internal static string? TryGet(string key, CultureInfo? culture = null) =>
        Resources.GetString(key, culture ?? CultureInfo.CurrentUICulture);
}
