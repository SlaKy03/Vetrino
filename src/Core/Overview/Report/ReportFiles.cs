using System.Text;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Overview.Report;

/// <summary>Where reports are saved and how they are named.</summary>
public static class ReportFiles
{
    /// <summary>Default folder: <c>%LOCALAPPDATA%\Vetrino\Reports</c>.</summary>
    public static string DefaultDirectory => Path.Combine(SafetyServices.DefaultDataDirectory, "Reports");

    /// <summary>A name such as <c>Vetrino-OFFICE-PC-20261208-2230.html</c>, safe on any file system.</summary>
    public static string SuggestedName(PcOverview overview)
    {
        ArgumentNullException.ThrowIfNull(overview);

        var invalid = Path.GetInvalidFileNameChars();
        var computer = new string((overview.Computer?.Name ?? "PC").Select(c => Array.IndexOf(invalid, c) >= 0 ? '_' : c).ToArray()).Trim();
        if (computer.Length == 0)
        {
            computer = "PC";
        }

        var stamp = overview.CollectedAt.ToString("yyyyMMdd-HHmm", System.Globalization.CultureInfo.InvariantCulture);
        return $"{AppInfo.Name}-{computer}-{stamp}.html";
    }

    /// <summary>
    /// Writes the report. Without <paramref name="overwrite"/> an existing file is never
    /// touched and an <see cref="IOException"/> is thrown.
    /// </summary>
    public static void Save(string html, string path, bool overwrite = false)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var full = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = new FileStream(full, overwrite ? FileMode.Create : FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(html);
    }
}
