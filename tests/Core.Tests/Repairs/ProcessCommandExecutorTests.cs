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

        var result = new ProcessCommandExecutor().Run(Cmd, "/d /c echo hello& exit /b 3", seen.Add, TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);

        Assert.Equal(3, result.ExitCode);
        Assert.Contains("hello", result.Output, StringComparison.Ordinal);
        Assert.Contains(seen, line => line.Contains("hello", StringComparison.Ordinal));
    }

    [Fact]
    public void Run_StartsTheToolInItsOwnFolder()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var result = new ProcessCommandExecutor().Run(Cmd, "/d /c cd", null, TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);

        Assert.Equal(Environment.SystemDirectory, result.Output.Trim(), ignoreCase: true);
    }

    // A program that keeps running for a minute, on Windows and elsewhere.
    private static (string Program, string Arguments) Slow => OperatingSystem.IsWindows()
        ? (Path.Combine(Environment.SystemDirectory, "ping.exe"), "-n 60 127.0.0.1")
        : ("/bin/sleep", "60");

    [Fact]
    public void Run_EndsTheProgramWhenItRunsLongerThanItsLimit()
    {
        var (program, arguments) = Slow;
        Assert.SkipUnless(File.Exists(program), "No slow program to run");
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var ended = Assert.Throws<CommandStoppedException>(() =>
            new ProcessCommandExecutor().Run(program, arguments, null, TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken));

        Assert.True(ended.TimedOut);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void Run_EndsTheProgramWhenItIsAskedToStop()
    {
        var (program, arguments) = Slow;
        Assert.SkipUnless(File.Exists(program), "No slow program to run");
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var ended = Assert.Throws<CommandStoppedException>(() =>
            new ProcessCommandExecutor().Run(program, arguments, null, TimeSpan.FromMinutes(5), stop.Token));

        Assert.False(ended.TimedOut);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void Run_WithALimitStillReturnsAProgramThatEndsInTime()
    {
        var program = OperatingSystem.IsWindows() ? Cmd : "/bin/sh";
        var arguments = OperatingSystem.IsWindows() ? "/d /c exit /b 0" : "-c true";
        Assert.SkipUnless(File.Exists(program), "No shell to run");

        var result = new ProcessCommandExecutor().Run(program, arguments, null, TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
    }
}
