namespace Vetrino.App.Views;

/// <summary>Helpers for long texts such as file paths, which must stay on one line in a list.</summary>
internal static class DisplayText
{
    /// <summary>
    /// Shortens a text in the middle, keeping the start and the end: for a path the end (the file name)
    /// is the part that matters. Returns the text unchanged when it already fits.
    /// </summary>
    public static string Shorten(string text, int max)
    {
        if (text.Length <= max || max < 8)
        {
            return text;
        }

        var keep = max - 1;
        var head = keep * 2 / 5;
        return string.Concat(text.AsSpan(0, head), "…", text.AsSpan(text.Length - (keep - head)));
    }
}
