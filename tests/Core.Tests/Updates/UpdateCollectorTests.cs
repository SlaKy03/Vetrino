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

        var snapshot = UpdateCollector.Collect(source);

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

        var snapshot = UpdateCollector.Collect(source, 5);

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

        var snapshot = UpdateCollector.Collect(source);

        Assert.Null(snapshot.History);
        Assert.Contains("0x80041234: Something odd.", snapshot.HistoryProblem, StringComparison.Ordinal);
    }

    [Fact]
    public void Collect_RestartFailure_OnlyLeavesThatLineOut()
    {
        var source = new FakeUpdateSource { RestartError = new InvalidOperationException("no") };

        var snapshot = UpdateCollector.Collect(source);

        Assert.Null(snapshot.RestartPending);
        Assert.NotNull(snapshot.Pending);
        Assert.NotNull(snapshot.History);
    }

    [Fact]
    public void Collect_ChecksArguments()
    {
        Assert.Throws<ArgumentNullException>(() => UpdateCollector.Collect(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => UpdateCollector.Collect(new FakeUpdateSource(), 0));
    }

    [Fact]
    public void UnavailableSource_ThrowsAndCannotTellRestart()
    {
        var source = new UnavailableUpdateSource();

        Assert.Throws<PlatformNotSupportedException>(() => source.SearchPending());
        Assert.Null(source.ReadRestartPending());
        Assert.NotNull(UpdateCollector.Collect(source).PendingProblem);
    }
}
