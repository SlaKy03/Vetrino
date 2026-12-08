using Vetrino.Core;

namespace Vetrino.Cli.Tests;

public class CommandRunnerTests
{
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    private int Run(params string[] args) => CommandRunner.Run(args, TextReader.Null, _output, _error);

    [Fact]
    public void NoArguments_ShowsHelp()
    {
        Assert.Equal(CommandRunner.Success, Run());
        Assert.Contains(AppInfo.Name, _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("version", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_error.ToString());
    }

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("/?")]
    [InlineData("HELP")]
    public void HelpAliases_ShowHelp(string command)
    {
        Assert.Equal(CommandRunner.Success, Run(command));
        Assert.Contains(AppInfo.Version, _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("version")]
    [InlineData("--version")]
    public void Version_PrintsOnlyTheVersion(string command)
    {
        Assert.Equal(CommandRunner.Success, Run(command));
        Assert.Equal(AppInfo.Version, _output.ToString().Trim());
    }

    [Fact]
    public void UnknownCommand_ReturnsUsageErrorAndNamesTheCommand()
    {
        Assert.Equal(CommandRunner.UsageError, Run("explode"));
        Assert.Contains("explode", _error.ToString(), StringComparison.Ordinal);
        Assert.Empty(_output.ToString());
    }
}
