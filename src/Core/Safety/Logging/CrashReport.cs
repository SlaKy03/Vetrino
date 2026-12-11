using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Vetrino.Core.Safety.Logging;

/// <summary>
/// Writes what is known about an error nobody handled to a text file next to the action log, so the reason is
/// not lost when the window has to close. The file holds the time, the version, the Windows version and the
/// error with its call stack; nothing about the PC's content is added.
/// </summary>
public static class CrashReport
{
    /// <summary>The text of the report.</summary>
    public static string Describe(Exception error, DateTimeOffset time, string version, string where)
    {
        ArgumentNullException.ThrowIfNull(error);

        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Vetrino {version}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Time: {time:yyyy-MM-dd HH:mm:ss zzz}");
        text.AppendLine(CultureInfo.InvariantCulture, $"System: {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");
        text.AppendLine(CultureInfo.InvariantCulture, $"Where: {where}");
        text.AppendLine();
        text.AppendLine(error.ToString());
        return text.ToString();
    }

    /// <summary>
    /// Saves the report in <paramref name="directory"/> and returns the file, or <c>null</c> when it cannot be
    /// written. It never throws: it runs while the program is already failing.
    /// </summary>
    public static string? Save(string directory, Exception error, DateTimeOffset time, string version, string where)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var file = Path.Combine(directory, string.Create(CultureInfo.InvariantCulture, $"error-{time:yyyyMMdd-HHmmss}.txt"));
            File.AppendAllText(file, Describe(error, time, version, where) + Environment.NewLine);
            return file;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }
}
