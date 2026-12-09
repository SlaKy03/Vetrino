using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Protection;
using Vetrino.Core.Tests.Safety;

namespace Vetrino.Core.Tests.Repairs;

/// <summary>Records the commands it is asked to run instead of running them.</summary>
internal sealed class FakeExecutor : ICommandExecutor
{
    public List<string> Calls { get; } = [];

    /// <summary>Lines "written" by every command.</summary>
    public string[] Lines { get; init; } = [];

    public Func<string, CommandResult?>? Handler { get; init; }

    public CommandResult Run(string programPath, string arguments, Action<string>? onLine)
    {
        Calls.Add($"{Path.GetFileName(programPath)} {arguments}");
        foreach (var line in Lines)
        {
            onLine?.Invoke(line);
        }

        return Handler?.Invoke(Calls[^1]) ?? new CommandResult(0, string.Join('\n', Lines));
    }
}

/// <summary>A fake Windows folder with empty tools in it, a user Temp folder and safe deletion over them.</summary>
internal sealed class RepairFixture : IDisposable
{
    private static readonly string[] Tools = ["sfc.exe", "dism.exe", "net.exe", "ipconfig.exe", "netsh.exe"];

    public RepairFixture(bool administrator = true, bool windows = true, FakeExecutor? executor = null, TimeProvider? time = null)
    {
        foreach (var tool in Tools)
        {
            Temp.CreateFile($@"Windows\System32\{tool}", "x");
        }

        Directory.CreateDirectory(Temp.Combine("UserTemp"));
        Directory.CreateDirectory(Temp.Combine("Windows", "Temp"));

        Environment = new RepairEnvironment
        {
            IsWindows = windows,
            IsAdministrator = administrator,
            SystemDirectory = Temp.Combine("Windows", "System32"),
            WindowsDirectory = Temp.Combine("Windows"),
            UserTempDirectory = Temp.Combine("UserTemp"),
            WindowsTempDirectory = Temp.Combine("Windows", "Temp"),
        };
        Executor = executor ?? new FakeExecutor();
        Safety = SafetyServices.Create(Temp.Combine("Data"), new PathEnvironment { WindowsDirectory = Temp.Combine("Windows") }, new FakeRegistryStore());
        Planner = new RepairPlanner(Environment, Executor, Safety.Deleter, time);
    }

    public TempFolder Temp { get; } = new();

    public RepairEnvironment Environment { get; }

    public FakeExecutor Executor { get; }

    public SafetyServices Safety { get; }

    public RepairPlanner Planner { get; }

    public RunReport Run(RepairId id, ExecutionMode mode, bool confirm = true, Action<string>? onOutput = null) =>
        Safety.CreateRunner(new FakePrompt(confirm)).Run(Planner.Plan(id, onOutput), mode);

    public void Dispose() => Temp.Dispose();
}

/// <summary>A clock that always says the same time.</summary>
internal sealed class FixedTime(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
