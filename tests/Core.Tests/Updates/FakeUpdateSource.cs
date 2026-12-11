using Vetrino.Core.Updates;

namespace Vetrino.Core.Tests.Updates;

internal sealed class FakeUpdateSource : IUpdateSource
{
    public List<PendingUpdate> Pending { get; } = [];

    public List<UpdateHistoryEntry> History { get; } = [];

    public bool? Restart { get; set; }

    public Exception? SearchError { get; set; }

    public Exception? HistoryError { get; set; }

    public Exception? RestartError { get; set; }

    public int? LastHistoryMax { get; private set; }

    /// <summary>True once the search was asked for.</summary>
    public bool SearchStarted { get; private set; }

    /// <summary>Runs while the history is read, for tests that cancel in the middle of a read.</summary>
    public Action? OnReadHistory { get; set; }

    /// <summary>Runs while the search is running.</summary>
    public Action? OnSearch { get; set; }

    public IReadOnlyList<PendingUpdate> SearchPending()
    {
        SearchStarted = true;
        OnSearch?.Invoke();
        return SearchError is null ? Pending : throw SearchError;
    }

    public IReadOnlyList<UpdateHistoryEntry> ReadHistory(int max)
    {
        LastHistoryMax = max;
        OnReadHistory?.Invoke();
        return HistoryError is null ? [.. History.Take(max)] : throw HistoryError;
    }

    public bool? ReadRestartPending() => RestartError is null ? Restart : throw RestartError;
}
