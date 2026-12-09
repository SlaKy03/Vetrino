using Vetrino.Core.Events;

namespace Vetrino.Cli.Tests;

public sealed class EventsCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoCliEvents", Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly FakeEventSource _events = new();

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private int Run(params string[] args) =>
        CommandRunner.Run(args, TextReader.Null, _output, _error, overviewSource: () => new FakeOverviewSource(), reportDirectory: _root, eventSource: () => _events);

    [Fact]
    public void Events_ExplainsTheBlueScreenAndTheRecurringError()
    {
        Assert.Equal(CommandRunner.Success, Run("events"));

        var text = _output.ToString();
        Assert.Contains("Event log diagnosis", text, StringComparison.Ordinal);
        Assert.Contains("WHEA_UNCORRECTABLE_ERROR", text, StringComparison.Ordinal);
        Assert.Contains("Recurring errors", text, StringComparison.Ordinal);
        Assert.Contains("SomeVendor (event 77)", text, StringComparison.Ordinal);
        Assert.Contains("[!]", text, StringComparison.Ordinal);
        Assert.Empty(_error.ToString());
    }

    [Fact]
    public void Events_DefaultsToThirtyDays()
    {
        Run("events");

        Assert.InRange((DateTimeOffset.Now - _events.LastSince!.Value).TotalDays, 29.9, 30.1);
    }

    [Fact]
    public void Events_WithDays_LooksBackThatFar()
    {
        Assert.Equal(CommandRunner.Success, Run("events", "--days", "7"));

        Assert.InRange((DateTimeOffset.Now - _events.LastSince!.Value).TotalDays, 6.9, 7.1);
        Assert.Contains("7 days", _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("366")]
    [InlineData("-3")]
    [InlineData("many")]
    public void Events_InvalidDays_IsAUsageError(string days)
    {
        Assert.Equal(CommandRunner.UsageError, Run("events", "--days", days));
        Assert.Contains("--days", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Events_DaysWithoutValue_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run("events", "--days"));
    }

    [Fact]
    public void Events_UnknownOption_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run("events", "--bogus"));
        Assert.Contains("--bogus", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Events_OnAnUnsupportedSystem_SaysSoAndFails()
    {
        var exit = CommandRunner.Run(["events"], TextReader.Null, _output, _error, eventSource: () => throw new PlatformNotSupportedException());

        Assert.Equal(CommandRunner.Failure, exit);
        Assert.Contains("only on Windows", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Report_IncludesTheDiagnosis()
    {
        Assert.Equal(CommandRunner.Success, Run("report"));

        var html = File.ReadAllText(Assert.Single(Directory.GetFiles(_root, "*.html")));
        Assert.Contains("Event log diagnosis", html, StringComparison.Ordinal);
        Assert.Contains("WHEA_UNCORRECTABLE_ERROR", html, StringComparison.Ordinal);
        Assert.Contains("SomeVendor (event 77)", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Report_WithNoEvents_LeavesTheDiagnosisOut()
    {
        Assert.Equal(CommandRunner.Success, Run("report", "--no-events"));

        var html = File.ReadAllText(Assert.Single(Directory.GetFiles(_root, "*.html")));
        Assert.DoesNotContain("Event log diagnosis", html, StringComparison.Ordinal);
        Assert.Null(_events.LastSince);
    }

    [Fact]
    public void Report_WithDays_PassesThemOn()
    {
        Assert.Equal(CommandRunner.Success, Run("report", "--days", "14"));

        Assert.InRange((DateTimeOffset.Now - _events.LastSince!.Value).TotalDays, 13.9, 14.1);
    }

    [Fact]
    public void Report_InvalidDays_IsAUsageErrorAndWritesNothing()
    {
        Assert.Equal(CommandRunner.UsageError, Run("report", "--days", "0"));
        Assert.False(Directory.Exists(_root));
    }

    [Fact]
    public void Report_WithoutAnEventSource_DoesNotTouchTheRealLogs()
    {
        // The overview source is a fake and no event source is given: the report has no diagnosis.
        var exit = CommandRunner.Run(["report"], TextReader.Null, _output, _error, overviewSource: () => new FakeOverviewSource(), reportDirectory: _root);

        Assert.Equal(CommandRunner.Success, exit);
        var html = File.ReadAllText(Assert.Single(Directory.GetFiles(_root, "*.html")));
        Assert.DoesNotContain("Event log diagnosis", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Help_ListsTheEventsCommand()
    {
        Assert.Equal(CommandRunner.Success, Run("help"));

        Assert.Contains("events", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("--no-events", _output.ToString(), StringComparison.Ordinal);
    }
}
