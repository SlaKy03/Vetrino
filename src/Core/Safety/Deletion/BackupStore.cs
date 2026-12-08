using System.Globalization;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>
/// Hands out new, unique file names for backups, grouped in one folder per day:
/// <c>Backups\2026-12-08\103015-123-Old Vendor.zip</c>.
/// </summary>
public sealed class BackupStore
{
    private const int MaxLabelLength = 60;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();

    public BackupStore(string directory, TimeProvider? time = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory = directory;
        _time = time ?? TimeProvider.System;
    }

    public string Directory { get; }

    /// <summary>
    /// Creates the day folder and returns a file path that does not exist yet.
    /// <paramref name="label"/> is made safe for a file name.
    /// </summary>
    public string NewFile(string label, string extension)
    {
        var now = _time.GetLocalNow();
        var day = Path.Combine(Directory, now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        var stem = $"{now.ToString("HHmmss-fff", CultureInfo.InvariantCulture)}-{SafeLabel(label)}";

        lock (_gate)
        {
            System.IO.Directory.CreateDirectory(day);
            var path = Path.Combine(day, stem + extension);
            for (var n = 2; File.Exists(path); n++)
            {
                path = Path.Combine(day, $"{stem}-{n}{extension}");
            }

            // Reserve the name so a parallel caller cannot pick it.
            using (File.Create(path))
            {
            }

            return path;
        }
    }

    internal static string SafeLabel(string label)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = label.Select(c => invalid.Contains(c) || c is '\\' or '/' or ':' ? '_' : c).ToArray();
        var safe = new string(chars).Trim(' ', '.', '_');
        if (safe.Length > MaxLabelLength)
        {
            safe = safe[..MaxLabelLength].TrimEnd(' ', '.');
        }

        return safe.Length == 0 ? "item" : safe;
    }
}
