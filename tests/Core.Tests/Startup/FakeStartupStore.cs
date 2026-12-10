using Vetrino.Core.Startup;

namespace Vetrino.Core.Tests.Startup;

/// <summary>Keeps the state of startup items in memory and records every change it is asked for.</summary>
internal sealed class FakeStartupStore : IStartupStore
{
    private readonly Dictionary<string, StartupStatus> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<StartupEntry> _entries = [];

    public List<string> Changes { get; } = [];

    public List<string> Problems { get; } = [];

    /// <summary>Thrown by <see cref="ReadStatus"/> when set.</summary>
    public Exception? ReadFailure { get; set; }

    /// <summary>When true, <see cref="SetEnabled"/> does nothing, as if Windows ignored the change.</summary>
    public bool IgnoreChanges { get; set; }

    public StartupEntry Add(
        string name,
        StartupKind kind = StartupKind.RunKey,
        bool machineWide = false,
        bool enabled = true,
        string? command = null,
        bool locked = false)
    {
        var key = kind == StartupKind.ScheduledTask ? @"\Vendor\" + name : name;
        var entry = new StartupEntry(
            StartupEntry.MakeId(kind, machineWide, key),
            kind,
            name,
            command ?? $@"C:\Program Files\{name}\{name}.exe",
            "test",
            machineWide,
            enabled,
            key,
            locked);
        _entries.Add(entry);
        _states[entry.Id] = new StartupStatus(enabled, locked);
        return entry;
    }

    public void Remove(StartupEntry entry) => _states.Remove(entry.Id);

    public void SetState(StartupEntry entry, bool enabled, bool locked = false) => _states[entry.Id] = new StartupStatus(enabled, locked);

    public StartupList ReadAll() =>
        new([.. _entries.Where(e => _states.ContainsKey(e.Id)).Select(e => e with { IsEnabled = _states[e.Id].IsEnabled })], Problems);

    public StartupStatus? ReadStatus(StartupEntry entry)
    {
        if (ReadFailure is not null)
        {
            throw ReadFailure;
        }

        return _states.TryGetValue(entry.Id, out var status) ? status : null;
    }

    public void SetEnabled(StartupEntry entry, bool enabled)
    {
        Changes.Add($"{(enabled ? "on" : "off")} {entry.Id}");
        if (!IgnoreChanges)
        {
            _states[entry.Id] = _states[entry.Id] with { IsEnabled = enabled };
        }
    }
}
