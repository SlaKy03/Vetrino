namespace Vetrino.Core.Settings;

/// <summary>
/// Remembers the chosen <see cref="ThemeMode"/> in one small text file in Vetrino's own folder.
/// Reading or writing never throws: a missing, unreadable or invalid file means "follow Windows".
/// </summary>
public static class ThemeSetting
{
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vetrino", "theme.txt");

    public static ThemeMode Load(string? path = null)
    {
        try
        {
            var text = File.ReadAllText(path ?? DefaultPath).Trim();
            return Enum.TryParse<ThemeMode>(text, ignoreCase: true, out var mode) && Enum.IsDefined(mode)
                ? mode
                : ThemeMode.System;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return ThemeMode.System;
        }
    }

    /// <returns><see langword="true"/> when the choice was saved.</returns>
    public static bool Save(ThemeMode mode, string? path = null)
    {
        try
        {
            path ??= DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, mode.ToString());
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }
}
