using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vetrino.Core.Safety.Logging;

/// <summary>
/// Action log stored as JSON Lines: one file per day, one JSON object per line,
/// so a damaged line never makes the rest of the file unreadable.
/// </summary>
public sealed class JsonLinesActionLog : IActionLog
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },

        // A line cut short or edited by hand is skipped instead of giving an entry with missing values.
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly Lock _gate = new();

    public JsonLinesActionLog(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory = directory;
    }

    /// <summary>Folder that holds the log files.</summary>
    public string Directory { get; }

    /// <summary>Full path of the log file for the given day.</summary>
    public string FileFor(DateTimeOffset time) =>
        Path.Combine(Directory, $"actions-{time.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.jsonl");

    public void Write(ActionLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var line = JsonSerializer.Serialize(entry, JsonOptions) + Environment.NewLine;

        lock (_gate)
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.AppendAllText(FileFor(entry.Time), line);
        }
    }

    /// <summary>
    /// Reads back every entry of a log file, skipping lines that cannot be parsed. The file is opened so that
    /// a run can keep writing to it at the same time, for example while the activity page reads it.
    /// </summary>
    public static IReadOnlyList<ActionLogEntry> ReadFile(string path)
    {
        var entries = new List<ActionLogEntry>();
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            try
            {
                if (JsonSerializer.Deserialize<ActionLogEntry>(line, JsonOptions) is { } entry)
                {
                    entries.Add(entry);
                }
            }
            catch (JsonException)
            {
                // A damaged line must not hide the others.
            }
        }

        return entries;
    }
}
