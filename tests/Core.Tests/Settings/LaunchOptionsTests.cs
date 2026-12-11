using Vetrino.Core.Settings;

namespace Vetrino.Core.Tests.Settings;

public sealed class LaunchOptionsTests
{
    [Fact]
    public void Parse_WithoutArguments_IsANormalStart()
    {
        var options = LaunchOptions.Parse([]);

        Assert.False(options.Simulation);
        Assert.Null(options.Page);
    }

    [Fact]
    public void Parse_ReadsTheSimulationSwitchAndThePage()
    {
        var options = LaunchOptions.Parse(["--SIMULATE", "--page", "Cleanup"]);

        Assert.True(options.Simulation);
        Assert.Equal("cleanup", options.Page);
    }

    [Theory]
    [InlineData("--page")]
    [InlineData("--page", "nowhere")]
    [InlineData("--page", "--simulate")]
    [InlineData("/elevate", "cleanup")]
    public void Parse_IgnoresWhatItDoesNotKnow(params string[] arguments)
    {
        var options = LaunchOptions.Parse(arguments);

        Assert.False(options.Simulation);
        Assert.Null(options.Page);
    }

    [Fact]
    public void ToArguments_RoundTrips()
    {
        foreach (var page in LaunchOptions.Pages)
        {
            var options = new LaunchOptions(Simulation: true, page);

            Assert.Equal(options, LaunchOptions.Parse(options.ToArguments()));
        }

        Assert.Empty(new LaunchOptions().ToArguments());
        Assert.Equal([LaunchOptions.SimulateSwitch], new LaunchOptions(Simulation: true).ToArguments());
    }

    [Fact]
    public void ToArguments_LeavesOutAPageThatDoesNotExist() =>
        Assert.Empty(new LaunchOptions(Page: "nowhere").ToArguments());
}
