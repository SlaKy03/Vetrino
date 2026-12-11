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

    public IReadOnlyList<PendingUpdate> SearchPending() => SearchError is null ? Pending : throw SearchError;

    public IReadOnlyList<UpdateHistoryEntry> ReadHistory(int max)
    {
        LastHistoryMax = max;
        return HistoryError is null ? [.. History.Take(max)] : throw HistoryError;
    }

    public bool? ReadRestartPending() => RestartError is null ? Restart : throw RestartError;
}
