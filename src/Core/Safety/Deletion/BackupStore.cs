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

    public BackupStore(string directory, TimeProvider? time = null, int keepDays = DefaultKeepDays)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentOutOfRangeException.ThrowIfLessThan(keepDays, 1);
        Directory = directory;
        _time = time ?? TimeProvider.System;
        KeepDays = keepDays;
    }

    public string Directory { get; }

    /// <summary>The retention used when the user has not chosen one.</summary>
    public const int DefaultKeepDays = 7;

    /// <summary>Backups are kept at least this many days; older day folders may be removed from the Cleanup page.</summary>
    public int KeepDays { get; }

    /// <summary>The totals shown on the Cleanup page: how much the backups take and how much of it has expired.</summary>
    public BackupSummary Summary()
    {
        var days = Days();
        var expired = days.Where(d => IsOld(d.Day)).ToList();
        return new BackupSummary(Directory, days.Sum(d => d.Bytes), days.Count, expired.Sum(d => d.Bytes), expired.Count, KeepDays);
    }

    /// <summary>The day folders found, oldest first, with their size. Nothing when there are no backups yet.</summary>
    public IReadOnlyList<BackupDay> Days()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return [];
        }

        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false };
        return
        [
            .. new DirectoryInfo(Directory).EnumerateDirectories("*", options)
                .Where(d => !d.Attributes.HasFlag(FileAttributes.ReparsePoint))
                .Select(d => TryParseDay(d.Name, out var day) ? new BackupDay(d.FullName, day, SizeOf(d)) : null)
                .OfType<BackupDay>()
                .OrderBy(d => d.Day),
        ];
    }

    /// <summary>True when backups of that day are older than <see cref="KeepDays"/>.</summary>
    public bool IsOld(DateOnly day) =>
        day.AddDays(KeepDays) < DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    /// <summary>Removal of an old day folder, checked and logged like every other change.</summary>
    public IChange RemoveDay(string folder) => new RemoveBackupDayChange(folder, this);

    internal static bool TryParseDay(string name, out DateOnly day) =>
        DateOnly.TryParseExact(name, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    private static long SizeOf(DirectoryInfo folder)
    {
        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        try
        {
            return folder.EnumerateFiles("*", options).Sum(f => f.Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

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

/// <summary>What the backups take, and how much of it is older than the retention.</summary>
public sealed record BackupSummary(string Folder, long Bytes, int Days, long ExpiredBytes, int ExpiredDays, int KeepDays);

/// <summary>One day folder of backups.</summary>
public sealed record BackupDay(string Path, DateOnly Day, long Bytes);
