using Vetrino.Core.Cleanup;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Overview.Windows;
using Vetrino.Core.Repairs.Cbs;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Repairs.RestorePoints;
using Vetrino.Core.Repairs.Services;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;

namespace Vetrino.Core.Repairs;

/// <summary>How a running repair is followed from outside.</summary>
/// <param name="OnOutput">Receives the output of the commands while they run.</param>
/// <param name="Stop">When signalled, the command that is running is ended and the ones after it are not started.</param>
public sealed record RepairRun(Action<string>? OnOutput = null, CancellationToken Stop = default);

/// <summary>
/// Builds the <see cref="ActionPlan"/> of each repair. A plan only lists changes: simulation,
/// confirmation, the log and the safety checks are done by <see cref="ActionRunner"/>, and every
/// deletion goes through <see cref="SafeDeleter"/> with its backup.
/// </summary>
public sealed class RepairPlanner
{
    /// <summary>Temporary files younger than this are left alone: a program may still use them.</summary>
    public static readonly TimeSpan TempFileAge = TempRules.Age;

    private static readonly string[] UpdateServices = ["wuauserv", "cryptSvc", "bits", "msiserver"];

    private static readonly int[] DismCodes = [0, CommandSpec.RestartRequired];

    private readonly RepairEnvironment _environment;
    private readonly ICommandExecutor _executor;
    private readonly SafeDeleter _deleter;
    private readonly TimeProvider _time;
    private readonly IRestorePointService _restorePoints;
    private readonly ICbsLogReader _cbsLog;
    private readonly IServiceControl _services;
    private readonly BackupStore? _backups;
    private readonly Func<NetworkInfo?> _network;

    public RepairPlanner(
        RepairEnvironment environment,
        ICommandExecutor executor,
        SafeDeleter deleter,
        TimeProvider? time = null,
        IRestorePointService? restorePoints = null,
        ICbsLogReader? cbsLog = null,
        IServiceControl? services = null,
        BackupStore? backups = null,
        Func<NetworkInfo?>? network = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(executor);
        ArgumentNullException.ThrowIfNull(deleter);

        _environment = environment;
        _executor = executor;
        _deleter = deleter;
        _time = time ?? TimeProvider.System;
        _restorePoints = restorePoints ?? new UnavailableRestorePointService();
        _cbsLog = cbsLog ?? new FileCbsLogReader(Path.Combine(environment.WindowsDirectory, "Logs", "CBS", "CBS.log"));
        _services = services ?? new UnavailableServiceControl();
        _backups = backups;
        _network = network ?? (() => null);
    }

    /// <summary>A planner for the running system, deleting through the given safety services.</summary>
    public static RepairPlanner CreateDefault(SafetyServices safety)
    {
        ArgumentNullException.ThrowIfNull(safety);
        IRestorePointService restorePoints = OperatingSystem.IsWindows()
            ? new WindowsRestorePointService()
            : new UnavailableRestorePointService();
        IServiceControl services = OperatingSystem.IsWindows()
            ? new WindowsServiceControl()
            : new UnavailableServiceControl();
        static NetworkInfo? Network() => OperatingSystem.IsWindows() ? NetworkReader.Read() : null;
        return new RepairPlanner(
            RepairEnvironment.FromSystem(),
            new ProcessCommandExecutor(),
            safety.Deleter,
            restorePoints: restorePoints,
            services: services,
            backups: safety.Backups,
            network: Network);
    }

    /// <summary>Plans a repair. <paramref name="onOutput"/> receives the output of its commands while they run.</summary>
    public ActionPlan Plan(RepairId id, Action<string>? onOutput = null) => Plan(id, new RepairRun(onOutput));

    /// <summary>Plans a repair that can be followed and stopped while it runs.</summary>
    public ActionPlan Plan(RepairId id, RepairRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        var (onOutput, stop) = run;

        CommandChange Command(string program, string arguments, int[]? successCodes = null, TimeSpan? limit = null) =>
            new(new CommandSpec(program, arguments, successCodes, limit), _environment, _executor, onOutput, stop);

        var title = RepairCatalog.Get(id).Title;
        return new ActionPlan(title, id switch
        {
            RepairId.RestorePoint => [new RestorePointChange(Text.Get(TextKeys.RepairRestorePointName), _restorePoints, _environment)],
            RepairId.SystemFiles => [new SfcChange(Command("sfc.exe", "/scannow", limit: CommandSpec.LongLimit), _cbsLog, _time)],

            // The documented order: a quick check, a full scan, then the repair itself.
            // DISM ends with 3010 when the work is done but needs a restart.
            RepairId.ComponentStore =>
            [
                Command("dism.exe", "/Online /Cleanup-Image /CheckHealth", DismCodes, CommandSpec.LongLimit),
                Command("dism.exe", "/Online /Cleanup-Image /ScanHealth", DismCodes, CommandSpec.LongLimit),
                Command("dism.exe", "/Online /Cleanup-Image /RestoreHealth", DismCodes, CommandSpec.LongLimit),
            ],
            RepairId.WindowsUpdate => WindowsUpdate(),
            RepairId.DnsCache => [Command("ipconfig.exe", "/flushdns")],
            RepairId.Network =>
            [
                // A copy of the settings comes first: the reset forgets addresses and DNS servers typed by hand.
                .. SaveNetworkSettings(),
                Command("ipconfig.exe", "/flushdns"),
                Command("netsh.exe", "winsock reset"),
                Command("netsh.exe", "int ip reset"),
            ],
            RepairId.TempFiles => TempFiles(),
            _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
        })
        {
            // A folder is renamed only after its services stopped; the services are started again in any case.
            // The network is reset only once a copy of its settings is saved.
            StopsAtFirstFailure = id is RepairId.WindowsUpdate or RepairId.Network,
        };
    }

    private IEnumerable<IChange> SaveNetworkSettings() =>
        _backups is null ? [] : [new SaveNetworkSettingsChange(_network, _backups, _environment)];

    // Stop the services, rename their folders so Windows makes new ones, start the services again.
    private List<IChange> WindowsUpdate()
    {
        var changes = new List<IChange>();
        changes.AddRange(UpdateServices.Select(s => ServiceChange.Stop(s, _services, _environment)));
        changes.AddRange(_environment.RenamableFolders.Select(f => new RenameFolderChange(f, _environment, _time)));
        changes.AddRange(UpdateServices.Select(s => ServiceChange.Start(s, _services, _environment)));
        changes.AddRange(ServiceChange.StartDependents(UpdateServices, _services, _environment));
        return changes;
    }

    // Windows\Temp is only cleaned with administrator rights: without them every item would just fail.
    private List<IChange> TempFiles()
    {
        var folders = new List<string> { _environment.UserTempDirectory };
        if (_environment.IsAdministrator)
        {
            folders.Add(_environment.WindowsTempDirectory);
        }

        var cutoff = _time.GetUtcNow().UtcDateTime - TempRules.Age;
        return
        [
            .. folders
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .SelectMany(f => TempRules.RemovableEntries(f, cutoff))
                .Select(entry => _deleter.DeletePath(entry.FullName)),
        ];
    }
}
