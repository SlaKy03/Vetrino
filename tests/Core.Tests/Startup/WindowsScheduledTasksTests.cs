using System.Runtime.Versioning;
using Vetrino.Core.Startup;
using Vetrino.Core.Startup.Windows;

namespace Vetrino.Core.Tests.Startup;

/// <summary>
/// Uses the real Task Scheduler. Reading is safe anywhere; the test that creates a task runs only on the
/// build server, so a developer's PC never gets a task from the tests.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsScheduledTasksTests
{
    /// <summary>TASK_CREATE_OR_UPDATE.</summary>
    private const int CreateOrUpdate = 6;

    /// <summary>TASK_LOGON_INTERACTIVE_TOKEN: runs as the current user, only when logged on.</summary>
    private const int InteractiveToken = 3;

    private static bool OnBuildServer => Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

    [Fact]
    public void Read_NeverListsTheTasksOfWindows()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Task Scheduler");

        var problems = new List<string>();
        var tasks = new WindowsScheduledTasks().Read(problems);

        Assert.All(tasks, t =>
        {
            Assert.Equal(StartupKind.ScheduledTask, t.Kind);
            Assert.False(StartupRules.IsWindowsTaskFolder(StartupRules.TaskFolder(t.Key)), t.Key);
            Assert.StartsWith(@"\", t.Key, StringComparison.Ordinal);
            Assert.Equal("task:" + t.Key, t.Id);
        });
    }

    [Fact]
    public void ATaskOfTheTests_CanBeTurnedOffAndBackOn()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows() && OnBuildServer, "Creates a scheduled task: build server only");

        var name = "VetrinoTest-" + Guid.NewGuid().ToString("N");
        var service = Com.Create("Schedule.Service");
        Com.Call(service, "Connect");
        var root = Com.Required(Com.Call(service, "GetFolder", @"\"), "GetFolder");

        // A task with no trigger that would only run "cmd /c exit": it never starts by itself.
        var definition = Com.Required(Com.Call(service, "NewTask", 0), "NewTask");
        var action = Com.Required(Com.Call(Com.Required(Com.Get(definition, "Actions"), "Actions"), "Create", 0), "Create");
        Com.Set(action, "Path", Path.Combine(Environment.SystemDirectory, "cmd.exe"));
        Com.Set(action, "Arguments", "/c exit 0");
        Com.Call(root, "RegisterTaskDefinition", name, definition, CreateOrUpdate, null, null, InteractiveToken, null);

        try
        {
            var tasks = new WindowsScheduledTasks();
            var entry = Assert.Single(tasks.Read([]), t => t.Key == @"\" + name);
            Assert.True(entry.IsEnabled);
            Assert.Contains("cmd.exe", entry.Command, StringComparison.OrdinalIgnoreCase);
            Assert.False(entry.IsProtected);

            tasks.SetEnabled(entry, false);
            Assert.Equal(new StartupStatus(false), tasks.ReadStatus(entry));
            Assert.False(Assert.Single(tasks.Read([]), t => t.Key == @"\" + name).IsEnabled);

            tasks.SetEnabled(entry, true);
            Assert.Equal(new StartupStatus(true), tasks.ReadStatus(entry));
        }
        finally
        {
            Com.Call(root, "DeleteTask", name, 0);
        }

        Assert.Null(new WindowsScheduledTasks().ReadStatus(new StartupEntry(
            "task:\\" + name, StartupKind.ScheduledTask, name, string.Empty, "test", true, true, @"\" + name)));
    }

    [Fact]
    public void ATaskThatDoesNotExist_IsNotFound()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Task Scheduler");

        var missing = @"\VetrinoMissing-" + Guid.NewGuid().ToString("N");
        var entry = new StartupEntry("task:" + missing, StartupKind.ScheduledTask, "x", string.Empty, "test", true, true, missing);

        Assert.Null(new WindowsScheduledTasks().ReadStatus(entry));
        Assert.Null(new WindowsScheduledTasks().ReadStatus(entry with { Key = @"\VetrinoMissingFolder\" + missing[1..] }));
    }

    [Fact]
    public void ATaskOfWindows_IsNeverChanged()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Task Scheduler");

        var path = @"\Microsoft\Windows\Defrag\ScheduledDefrag";
        var entry = new StartupEntry("task:" + path, StartupKind.ScheduledTask, "ScheduledDefrag", string.Empty, "test", true, true, path);

        Assert.Throws<InvalidOperationException>(() => new WindowsScheduledTasks().SetEnabled(entry, false));
    }
}
