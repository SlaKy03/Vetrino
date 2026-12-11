using Vetrino.Core.Safety.Deletion;

namespace Vetrino.Core.Settings;

/// <summary>
/// How many days Vetrino keeps its own backups before the Cleanup page offers to remove them: 3, 7 or 30, saved in one
/// small text file in Vetrino's own folder. Reading or writing never throws: a missing, unreadable or invalid file
/// means the default of 7 days. Nothing is ever removed because of this number alone.
/// </summary>
public static class BackupRetentionSetting
{
    public static IReadOnlyList<int> Choices { get; } = [3, 7, 30];

    public static string PathIn(string dataDirectory) => Path.Combine(dataDirectory, "backup-days.txt");

    public static int Load(string path)
    {
        try
        {
            var text = File.ReadAllText(path).Trim();
            return int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var days) && Choices.Contains(days)
                ? days
                : BackupStore.DefaultKeepDays;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return BackupStore.DefaultKeepDays;
        }
    }

    /// <returns><see langword="true"/> when the choice was saved.</returns>
    public static bool Save(int days, string path)
    {
        if (!Choices.Contains(days))
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, days.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }
}
