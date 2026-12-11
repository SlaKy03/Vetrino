using System.Runtime.InteropServices;
using Vetrino.Core.Updates;

namespace Vetrino.Core.Tests.Updates;

public class UpdateCollectorTests
{
    private static PendingUpdate Pending(string title) => new(title, ["5034441"], 1024 * 1024, "Security Updates", false, true);

    [Fact]
    public void Collect_ReadsEveryPart()
    {
        var source = new FakeUpdateSource { Restart = true };
        source.Pending.Add(Pending("2024-01 Cumulative Update"));
        source.History.Add(new UpdateHistoryEntry(DateTimeOffset.UnixEpoch, "Old update", UpdateOperation.Install, UpdateResult.Succeeded, 0));

        var snapshot = UpdateCollector.Collect(source, cancellation: TestContext.Current.CancellationToken);

        Assert.Single(snapshot.Pending!);
        Assert.Single(snapshot.History!);
        Assert.True(snapshot.RestartPending);
        Assert.Null(snapshot.PendingProblem);
        Assert.Null(snapshot.HistoryProblem);
        Assert.Equal(UpdateCollector.DefaultHistory, source.LastHistoryMax);
    }

    [Fact]
    public void Collect_FailedSearch_StillReadsTheHistory_AndExplainsTheCode()
    {
        var source = new FakeUpdateSource
        {
            SearchError = new COMException("The server name could not be resolved.", unchecked((int)0x8024402C)),
        };
        source.History.Add(new UpdateHistoryEntry(DateTimeOffset.UnixEpoch, "Old update", UpdateOperation.Install, UpdateResult.Succeeded, 0));

        var snapshot = UpdateCollector.Collect(source, 5, TestContext.Current.CancellationToken);

        Assert.Null(snapshot.Pending);
        Assert.Contains("0x8024402C", snapshot.PendingProblem, StringComparison.Ordinal);
        Assert.Contains("proxy or update server", snapshot.PendingProblem, StringComparison.Ordinal);
        Assert.Single(snapshot.History!);
        Assert.Equal(5, source.LastHistoryMax);
    }

    [Fact]
    public void Collect_UnknownComError_ShowsCodeAndMessage()
    {
        var source = new FakeUpdateSource { HistoryError = new COMException("Something odd.", unchecked((int)0x80041234)) };

        var snapshot = UpdateCollector.Collect(source, cancellation: TestContext.Current.CancellationToken);

        Assert.Null(snapshot.History);
        Assert.Contains("0x80041234: Something odd.", snapshot.HistoryProblem, StringComparison.Ordinal);
    }

    [Fact]
    public void Collect_RestartFailure_OnlyLeavesThatLineOut()
    {
        var source = new FakeUpdateSource { RestartError = new InvalidOperationException("no") };

        var snapshot = UpdateCollector.Collect(source, cancellation: TestContext.Current.CancellationToken);

        Assert.Null(snapshot.RestartPending);
        Assert.NotNull(snapshot.Pending);
        Assert.NotNull(snapshot.History);
    }

    [Fact]
    public void Collect_TellsTheFirstLookBeforeTheSearch_WithTheHistoryAndNoUpdatesYet()
    {
        var source = new FakeUpdateSource { Restart = false };
        source.Pending.Add(Pending("2024-01 Cumulative Update"));
        source.History.Add(new UpdateHistoryEntry(DateTimeOffset.UnixEpoch, "Old update", UpdateOperation.Install, UpdateResult.Succeeded, 0));
        var seen = new List<(UpdateSnapshot Snapshot, bool SearchStarted)>();

        var final = UpdateCollector.Collect(source, cancellation: TestContext.Current.CancellationToken, firstLook: new Immediate<UpdateSnapshot>(s => seen.Add((s, source.SearchStarted))));

        var (first, searchStarted) = Assert.Single(seen);
        Assert.False(searchStarted);
        Assert.True(first.Searching);
        Assert.Null(first.Pending);
        Assert.Null(first.PendingProblem);
        Assert.Single(first.History!);
        Assert.False(first.RestartPending);
        Assert.False(final.Searching);
        Assert.Single(final.Pending!);
    }

    [Fact]
    public void Collect_FailedSearch_StillTellsTheFirstLookWithTheHistory()
    {
        var source = new FakeUpdateSource { SearchError = new COMException("No network.", unchecked((int)0x80072EE7)) };
        source.History.Add(new UpdateHistoryEntry(DateTimeOffset.UnixEpoch, "Old update", UpdateOperation.Install, UpdateResult.Succeeded, 0));
        var seen = new List<UpdateSnapshot>();

        var final = UpdateCollector.Collect(source, cancellation: TestContext.Current.CancellationToken, firstLook: new Immediate<UpdateSnapshot>(seen.Add));

        Assert.Single(seen);
        Assert.Single(seen[0].History!);
        Assert.Null(final.Pending);
        Assert.NotNull(final.PendingProblem);
        Assert.False(final.Searching);
        Assert.Single(final.History!);
    }

    [Fact]
    public void Collect_CancelledBeforeItStarts_ReadsNothing()
    {
        var source = new FakeUpdateSource();
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        Assert.Throws<OperationCanceledException>(() => UpdateCollector.Collect(source, cancellation: cancel.Token));

        Assert.Null(source.LastHistoryMax);
        Assert.False(source.SearchStarted);
    }

    [Fact]
    public void Collect_CancelledWhileTheHistoryIsRead_NeverStartsTheSearch()
    {
        using var cancel = new CancellationTokenSource();
        var source = new FakeUpdateSource { OnReadHistory = cancel.Cancel };

        Assert.Throws<OperationCanceledException>(() => UpdateCollector.Collect(source, cancellation: cancel.Token));

        Assert.False(source.SearchStarted);
    }

    [Fact]
    public void Collect_CancelledDuringTheSearch_ReturnsNoSnapshot()
    {
        using var cancel = new CancellationTokenSource();
        var source = new FakeUpdateSource { OnSearch = cancel.Cancel };

        Assert.Throws<OperationCanceledException>(() => UpdateCollector.Collect(source, cancellation: cancel.Token));
    }

    [Fact]
    public void Collect_ASourceThatThrowsCancellation_IsNotTurnedIntoAProblemText()
    {
        var source = new FakeUpdateSource { SearchError = new OperationCanceledException() };

        Assert.Throws<OperationCanceledException>(() => UpdateCollector.Collect(source, cancellation: TestContext.Current.CancellationToken));
    }

    // Progress<T> posts to another thread; the tests want the report where it is made.
    private sealed class Immediate<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }

    [Fact]
    public void Collect_ChecksArguments()
    {
        Assert.Throws<ArgumentNullException>(() => UpdateCollector.Collect(null!, cancellation: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => UpdateCollector.Collect(new FakeUpdateSource(), 0, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void UnavailableSource_ThrowsAndCannotTellRestart()
    {
        var source = new UnavailableUpdateSource();

        Assert.Throws<PlatformNotSupportedException>(() => source.SearchPending());
        Assert.Null(source.ReadRestartPending());
        Assert.NotNull(UpdateCollector.Collect(source, cancellation: TestContext.Current.CancellationToken).PendingProblem);
    }
}
