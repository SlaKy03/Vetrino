using Vetrino.Core.Updates;

namespace Vetrino.Cli.Tests;

public sealed class UpdatesCommandTests
{
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly FakeUpdateSource _updates = new();

    private int Run(params string[] args) =>
        CommandRunner.Run(args, TextReader.Null, _output, _error, updateSource: () => _updates);

    [Fact]
    public void Updates_ListsPendingAndHistory()
    {
        _updates.Pending.Add(new PendingUpdate("Cumulative Update", ["5034441"], 0, "Security Updates", false, false));
        _updates.History.Add(new UpdateHistoryEntry(DateTimeOffset.UnixEpoch, "Old update", UpdateOperation.Install, UpdateResult.Failed, unchecked((int)0x80240034)));

        Assert.Equal(CommandRunner.Success, Run("updates"));

        var text = _output.ToString();
        Assert.Contains("Waiting to install", text, StringComparison.Ordinal);
        Assert.Contains("Cumulative Update", text, StringComparison.Ordinal);
        Assert.Contains("0x80240034", text, StringComparison.Ordinal);
        Assert.Contains("[!]", text, StringComparison.Ordinal);
        Assert.Empty(_error.ToString());
    }

    [Fact]
    public void Updates_HistoryOption_LimitsTheEntries()
    {
        Assert.Equal(CommandRunner.Success, Run("updates", "--history", "7"));

        Assert.Equal(7, _updates.LastHistoryMax);
    }

    [Theory]
    [InlineData("--history")]
    [InlineData("--history", "0")]
    [InlineData("--history", "201")]
    [InlineData("--history", "abc")]
    public void Updates_BadHistoryOption_IsAUsageError(params string[] extra)
    {
        Assert.Equal(CommandRunner.UsageError, Run(["updates", .. extra]));

        Assert.NotEmpty(_error.ToString());
        Assert.Null(_updates.LastHistoryMax);
    }

    [Fact]
    public void Updates_UnknownOption_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run("updates", "--install"));

        Assert.Contains("--install", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Updates_FailedSearch_IsReported_NotCrashed()
    {
        _updates.SearchError = new InvalidOperationException("offline");

        Assert.Equal(CommandRunner.Success, Run("updates"));

        Assert.Contains("Could not search for updates: offline", _output.ToString(), StringComparison.Ordinal);
    }
}
