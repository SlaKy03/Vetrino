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
        Path.Combine(Directory, $"actions-{time:yyyy-MM-dd}.jsonl");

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

    /// <summary>Reads back every entry of a log file, skipping lines that cannot be parsed.</summary>
    public static IReadOnlyList<ActionLogEntry> ReadFile(string path)
    {
        var entries = new List<ActionLogEntry>();
        foreach (var line in File.ReadLines(path))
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
