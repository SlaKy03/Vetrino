namespace Vetrino.Core.Safety.Logging;

/// <summary>Keeps the entries in memory. Used by tests and to build the report of a session.</summary>
public sealed class MemoryActionLog : IActionLog
{
    private readonly List<ActionLogEntry> _entries = [];
    private readonly Lock _gate = new();

    public IReadOnlyList<ActionLogEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return [.. _entries];
            }
        }
    }

    public void Write(ActionLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (_gate)
        {
            _entries.Add(entry);
        }
    }
}
