using System.Globalization;

namespace Vetrino.Core.Repairs.Cbs;

/// <summary>Reads the System File Checker lines of <c>CBS.log</c>. Windows and the tests each have their own source.</summary>
public interface ICbsLogReader
{
    /// <summary>The <c>[SR]</c> lines written at or after the given local time.</summary>
    IReadOnlyList<string> ReadSince(DateTime localStart);
}

/// <summary>Reads <c>CBS.log</c> from disk without locking it, looking only at the newest part of the file.</summary>
public sealed class FileCbsLogReader(string path) : ICbsLogReader
{
    private const long MaxBytes = 64L * 1024 * 1024;
    private const int TimestampLength = 19;

    public IReadOnlyList<string> ReadSince(DateTime localStart)
    {
        var lines = new List<string>();

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > MaxBytes)
        {
            stream.Seek(-MaxBytes, SeekOrigin.End);
        }

        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            if (line.Contains("[SR]", StringComparison.Ordinal) && IsSince(line, localStart))
            {
                lines.Add(line);
            }
        }

        return lines;
    }

    // Lines start with "2026-12-09 20:30:01, Info ...". Lines without a time belong to the previous one and are left out.
    private static bool IsSince(string line, DateTime localStart) =>
        line.Length >= TimestampLength
        && DateTime.TryParseExact(
            line.AsSpan(0, TimestampLength), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
        && time >= localStart;
}
