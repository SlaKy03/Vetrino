using Vetrino.Core.Repairs.Execution;

namespace Vetrino.Core.Tests.Repairs;

public class ProcessCommandExecutorTests
{
    private static string Cmd => Path.Combine(Environment.SystemDirectory, "cmd.exe");

    [Fact]
    public void Run_ReturnsTheExitCodeAndTheOutput()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");
        var seen = new List<string>();

        var result = new ProcessCommandExecutor().Run(Cmd, "/d /c echo hello& exit /b 3", seen.Add);

        Assert.Equal(3, result.ExitCode);
        Assert.Contains("hello", result.Output, StringComparison.Ordinal);
        Assert.Contains(seen, line => line.Contains("hello", StringComparison.Ordinal));
    }

    [Fact]
    public void Run_StartsTheToolInItsOwnFolder()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var result = new ProcessCommandExecutor().Run(Cmd, "/d /c cd", null);

        Assert.Equal(Environment.SystemDirectory, result.Output.Trim(), ignoreCase: true);
    }
}
