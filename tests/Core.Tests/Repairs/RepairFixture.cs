using Vetrino.Core.Overview;
using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Cbs;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Repairs.RestorePoints;
using Vetrino.Core.Repairs.Services;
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

    /// <summary>The limit each command was given, in the order of <see cref="Calls"/>.</summary>
    public List<TimeSpan> Limits { get; } = [];

    /// <summary>What the command "does" when it is ended early: null runs it normally.</summary>
    public Func<string, CommandStoppedException?>? Stopped { get; init; }

    public CommandResult Run(string programPath, string arguments, Action<string>? onLine, TimeSpan limit, CancellationToken stop)
    {
        Limits.Add(limit);
        stop.ThrowIfCancellationRequested();
        var result = Run(programPath, arguments, onLine);
        return Stopped?.Invoke(Calls[^1]) is { } ended ? throw ended : result;
    }
}

/// <summary>Records the restore points it is asked for instead of asking Windows.</summary>
internal sealed class FakeRestorePoints : IRestorePointService
{
    public List<string> Requests { get; } = [];

    /// <summary>Null means the point is created.</summary>
    public string? Problem { get; init; }

    public RestorePointResult Create(string description)
    {
        Requests.Add(description);
        return Problem is null ? RestorePointResult.Success(42) : RestorePointResult.Failure(Problem);
    }
}

/// <summary>
/// Windows services in memory: the four Windows Update services exist and run, unless a test says
/// otherwise. Records what it is asked to do.
/// </summary>
internal sealed class FakeServices : IServiceControl
{
    public Dictionary<string, ServiceStatus> Services { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["wuauserv"] = new(ServiceState.Running, false),
        ["cryptSvc"] = new(ServiceState.Running, false),
        ["bits"] = new(ServiceState.Running, false),
        ["msiserver"] = new(ServiceState.Running, false),
    };

    public List<string> Calls { get; } = [];

    /// <summary>Gives the exception to throw for a call such as "stop cryptSvc", or null.</summary>
    public Func<string, Exception?>? Failure { get; init; }

    /// <summary>Running services that depend on a service, by the name of that service.</summary>
    public Dictionary<string, string[]> Dependents { get; } = new(StringComparer.OrdinalIgnoreCase);

    public ServiceStatus? GetStatus(string name) => Services.GetValueOrDefault(name);

    public IReadOnlyList<string> RunningDependents(string name) => Dependents.GetValueOrDefault(name, []);

    public void Stop(string name, TimeSpan timeout) => Change(name, "stop", ServiceState.Stopped);

    public void Start(string name, TimeSpan timeout) => Change(name, "start", ServiceState.Running);

    private void Change(string name, string verb, ServiceState state)
    {
        var call = $"{verb} {name}";
        Calls.Add(call);
        if (Failure?.Invoke(call) is { } failure)
        {
            throw failure;
        }

        Services[name] = Services[name] with { State = state };

        // Like Windows: stopping a service stops what depends on it, starting it brings nothing back.
        if (state == ServiceState.Stopped)
        {
            foreach (var dependent in Dependents.GetValueOrDefault(name, []))
            {
                Services[dependent] = Services[dependent] with { State = ServiceState.Stopped };
            }
        }
    }
}

/// <summary>Gives back chosen lines of CBS.log and remembers from when they were asked.</summary>
internal sealed class FakeCbsLog : ICbsLogReader
{
    public string[] Lines { get; init; } = [];

    public Exception? Failure { get; init; }

    public DateTime? AskedSince { get; private set; }

    public IReadOnlyList<string> ReadSince(DateTime localStart)
    {
        AskedSince = localStart;
        return Failure is null ? Lines : throw Failure;
    }
}

/// <summary>A fake Windows folder with empty tools in it, a user Temp folder and safe deletion over them.</summary>
internal sealed class RepairFixture : IDisposable
{
    private static readonly string[] Tools = ["sfc.exe", "dism.exe", "ipconfig.exe", "netsh.exe"];

    public RepairFixture(bool administrator = true, bool windows = true, FakeExecutor? executor = null, TimeProvider? time = null, FakeRestorePoints? restorePoints = null, FakeCbsLog? cbsLog = null, FakeServices? services = null)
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
        RestorePoints = restorePoints ?? new FakeRestorePoints();
        CbsLog = cbsLog ?? new FakeCbsLog();
        Services = services ?? new FakeServices();
        Planner = new RepairPlanner(Environment, Executor, Safety.Deleter, time, RestorePoints, CbsLog, Services, Safety.Backups, () => NetworkSettings);
    }

    public TempFolder Temp { get; } = new();

    public RepairEnvironment Environment { get; }

    public FakeExecutor Executor { get; }

    public SafetyServices Safety { get; }

    public FakeRestorePoints RestorePoints { get; }

    public FakeCbsLog CbsLog { get; }

    public FakeServices Services { get; }

    /// <summary>What "Windows" reports as the network settings; null when they cannot be read.</summary>
    public NetworkInfo? NetworkSettings { get; set; } = new(
    [
        new NetworkAdapterInfo("Ethernet", "Intel Ethernet", "00-11-22-33-44-55", ["192.168.1.50"], "192.168.1.1", ["192.168.1.10", "1.1.1.1"], false, 1_000_000_000),
        new NetworkAdapterInfo("Wi-Fi", "Wireless", null, ["10.0.0.7"], null, [], true, null),
    ]);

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
