using System.Diagnostics;
using System.Runtime.Versioning;
using Vetrino.Core.Programs.Windows;

namespace Vetrino.Core.Tests.Programs;

/// <summary>Runs cmd.exe in place of an uninstaller, only on the build server, where a window that opens is harmless.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsUninstallerRunnerTests
{
    private static bool OnBuildServer => Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

    private static string Cmd => Path.Combine(Environment.SystemDirectory, "cmd.exe");

    [Fact]
    public void TheExitCodeOfTheUninstaller_IsReturned()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows() && OnBuildServer, "Starts programs: build server only");

        Assert.Equal(7, new WindowsUninstallerRunner().Run(Cmd, "/c exit 7"));
    }

    [Fact]
    public void AnUninstallerThatStartsACopyOfItselfAndExits_IsWaitedFor()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows() && OnBuildServer, "Starts programs: build server only");

        // As many uninstallers do: start a second process that does the work, and exit at once.
        var watch = Stopwatch.StartNew();
        var code = new WindowsUninstallerRunner().Run(Cmd, "/c start \"\" /b cmd.exe /c ping -n 4 127.0.0.1 >nul & exit 0");

        Assert.Equal(0, code);
        Assert.True(watch.Elapsed >= TimeSpan.FromSeconds(2.5), $"Returned after {watch.Elapsed}");
    }
}
