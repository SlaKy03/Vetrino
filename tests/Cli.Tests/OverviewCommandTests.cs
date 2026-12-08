namespace Vetrino.Cli.Tests;

public sealed class OverviewCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoCliOverview", Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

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
        CommandRunner.Run(args, TextReader.Null, _output, _error, overviewSource: () => new FakeOverviewSource(), reportDirectory: _root);

    [Fact]
    public void Overview_PrintsSectionsAndMarksWarnings()
    {
        Assert.Equal(CommandRunner.Success, Run("overview"));

        var text = _output.ToString();
        Assert.Contains("Computer", text, StringComparison.Ordinal);
        Assert.Contains("TEST-PC", text, StringComparison.Ordinal);
        Assert.Contains("Security", text, StringComparison.Ordinal);
        Assert.Contains("[!]", text, StringComparison.Ordinal);
        Assert.Contains("[ok]", text, StringComparison.Ordinal);
        Assert.Empty(_error.ToString());
    }

    [Fact]
    public void Overview_OnAnUnsupportedSystem_SaysSoAndFails()
    {
        var exit = CommandRunner.Run(["overview"], TextReader.Null, _output, _error, overviewSource: () => throw new PlatformNotSupportedException());

        Assert.Equal(CommandRunner.Failure, exit);
        Assert.Contains("only on Windows", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Report_WritesAnHtmlFileInTheDefaultFolder()
    {
        Assert.Equal(CommandRunner.Success, Run("report"));

        var file = Assert.Single(Directory.GetFiles(_root, "Vetrino-TEST-PC-*.html"));
        Assert.Contains("TEST-PC", File.ReadAllText(file), StringComparison.Ordinal);
        Assert.Contains(file, _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Report_WithOutput_WritesThatFile()
    {
        var target = Path.Combine(_root, "ticket", "pc.html");

        Assert.Equal(CommandRunner.Success, Run("report", "--output", target));

        Assert.True(File.Exists(target));
    }

    [Fact]
    public void Report_DoesNotReplaceAFileWithoutForce()
    {
        Directory.CreateDirectory(_root);
        var target = Path.Combine(_root, "pc.html");
        File.WriteAllText(target, "old");

        Assert.Equal(CommandRunner.Failure, Run("report", "-o", target));

        Assert.Equal("old", File.ReadAllText(target));
        Assert.Contains("--force", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Report_WithForce_ReplacesTheFile()
    {
        Directory.CreateDirectory(_root);
        var target = Path.Combine(_root, "pc.html");
        File.WriteAllText(target, "old");

        Assert.Equal(CommandRunner.Success, Run("report", "--output", target, "--force"));

        Assert.Contains("TEST-PC", File.ReadAllText(target), StringComparison.Ordinal);
    }

    [Fact]
    public void Report_OutputWithoutAFileName_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run("report", "--output"));
        Assert.Contains("--output", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Report_UnknownOption_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run("report", "--bogus"));
        Assert.Contains("--bogus", _error.ToString(), StringComparison.Ordinal);
        Assert.False(Directory.Exists(_root));
    }

    [Fact]
    public void Report_UnwritableTarget_FailsWithAMessage()
    {
        Directory.CreateDirectory(_root);
        var blocker = Path.Combine(_root, "file.txt");
        File.WriteAllText(blocker, "x");

        // A folder cannot be created below a file.
        Assert.Equal(CommandRunner.Failure, Run("report", "--output", Path.Combine(blocker, "pc.html")));
        Assert.Contains("could not be saved", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Help_ListsTheNewCommands()
    {
        Run("help");

        Assert.Contains("overview", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("report", _output.ToString(), StringComparison.Ordinal);
    }
}
