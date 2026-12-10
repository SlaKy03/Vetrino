using Vetrino.Core.Localization;
using Vetrino.Core.Repairs.Cbs;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Repairs.RestorePoints;
using Vetrino.Core.Repairs.Services;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;

namespace Vetrino.Core.Repairs;

/// <summary>
/// Builds the <see cref="ActionPlan"/> of each repair. A plan only lists changes: simulation,
/// confirmation, the log and the safety checks are done by <see cref="ActionRunner"/>, and every
/// deletion goes through <see cref="SafeDeleter"/> with its backup.
/// </summary>
public sealed class RepairPlanner
{
    /// <summary>Temporary files younger than this are left alone: a program may still use them.</summary>
    public static readonly TimeSpan TempFileAge = TimeSpan.FromDays(1);

    /// <summary>
    /// Folders of Temp that are never cleaned. <c>.net</c> is where .NET unpacks single-file programs,
    /// Vetrino included: removing it would break programs that are running.
    /// </summary>
    private static readonly string[] KeptTempNames = [".net"];

    private static readonly string[] UpdateServices = ["wuauserv", "cryptSvc", "bits", "msiserver"];

    private static readonly int[] DismCodes = [0, CommandSpec.RestartRequired];

    private static readonly EnumerationOptions AllEntries = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = false,
        AttributesToSkip = 0,
    };

    private readonly RepairEnvironment _environment;
    private readonly ICommandExecutor _executor;
    private readonly SafeDeleter _deleter;
    private readonly TimeProvider _time;
    private readonly IRestorePointService _restorePoints;
    private readonly ICbsLogReader _cbsLog;
    private readonly IServiceControl _services;

    public RepairPlanner(
        RepairEnvironment environment,
        ICommandExecutor executor,
        SafeDeleter deleter,
        TimeProvider? time = null,
        IRestorePointService? restorePoints = null,
        ICbsLogReader? cbsLog = null,
        IServiceControl? services = null)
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
        return new RepairPlanner(RepairEnvironment.FromSystem(), new ProcessCommandExecutor(), safety.Deleter, restorePoints: restorePoints, services: services);
    }

    /// <summary>Plans a repair. <paramref name="onOutput"/> receives the output of its commands while they run.</summary>
    public ActionPlan Plan(RepairId id, Action<string>? onOutput = null)
    {
        var title = RepairCatalog.Get(id).Title;
        return new ActionPlan(title, id switch
        {
            RepairId.RestorePoint => [new RestorePointChange(Text.Get(TextKeys.RepairRestorePointName), _restorePoints, _environment)],
            RepairId.SystemFiles => [new SfcChange(Command("sfc.exe", "/scannow", onOutput), _cbsLog, _time)],
            RepairId.ComponentStore => ComponentStore(onOutput),
            RepairId.WindowsUpdate => WindowsUpdate(),
            RepairId.DnsCache => [Command("ipconfig.exe", "/flushdns", onOutput)],
            RepairId.Network => Network(onOutput),
            RepairId.TempFiles => TempFiles(),
            _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
        });
    }

    private CommandChange Command(string program, string arguments, Action<string>? onOutput, int[]? successCodes = null) =>
        new(new CommandSpec(program, arguments, successCodes), _environment, _executor, onOutput);

    // The documented order: a quick check, a full scan, then the repair itself.
    // DISM ends with 3010 when the work is done but needs a restart.
    private List<IChange> ComponentStore(Action<string>? onOutput) =>
    [
        Command("dism.exe", "/Online /Cleanup-Image /CheckHealth", onOutput, DismCodes),
        Command("dism.exe", "/Online /Cleanup-Image /ScanHealth", onOutput, DismCodes),
        Command("dism.exe", "/Online /Cleanup-Image /RestoreHealth", onOutput, DismCodes),
    ];

    // Stop the services, rename their folders so Windows makes new ones, start the services again.
    private List<IChange> WindowsUpdate()
    {
        var changes = new List<IChange>();
        changes.AddRange(UpdateServices.Select(s => ServiceChange.Stop(s, _services, _environment)));
        changes.AddRange(_environment.RenamableFolders.Select(f => new RenameFolderChange(f, _environment, _time)));
        changes.AddRange(UpdateServices.Select(s => ServiceChange.Start(s, _services, _environment)));
        return changes;
    }

    private List<IChange> Network(Action<string>? onOutput) =>
    [
        Command("ipconfig.exe", "/flushdns", onOutput),
        Command("netsh.exe", "winsock reset", onOutput),
        Command("netsh.exe", "int ip reset", onOutput),
    ];

    // Windows\Temp is only cleaned with administrator rights: without them every item would just fail.
    private List<IChange> TempFiles()
    {
        var folders = new List<string> { _environment.UserTempDirectory };
        if (_environment.IsAdministrator)
        {
            folders.Add(_environment.WindowsTempDirectory);
        }

        var cutoff = _time.GetUtcNow().UtcDateTime - TempFileAge;
        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false };
        var changes = new List<IChange>();

        foreach (var folder in folders.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", options))
            {
                if (KeptTempNames.Contains(entry.Name, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (IsOldAndUnused(entry, cutoff))
                {
                    changes.Add(_deleter.DeletePath(entry.FullName));
                }
            }
        }

        return changes;
    }

    /// <summary>
    /// True when nothing in the entry was created or changed after the cutoff and no file in it is open.
    /// A folder is checked down to its last file, so a setup that is unpacking into an old folder keeps
    /// it; the creation time counts too, because unpacked or copied files keep their old change time.
    /// Anything that cannot be read is treated as in use.
    /// </summary>
    private static bool IsOldAndUnused(FileSystemInfo entry, DateTime cutoff)
    {
        if (entry.CreationTimeUtc >= cutoff || entry.LastWriteTimeUtc >= cutoff)
        {
            return false;
        }

        if (entry is FileInfo file)
        {
            return !IsInUse(file);
        }

        // A link is removed as a link: what it points to is not deleted, so it is not checked.
        if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return true;
        }

        try
        {
            return ((DirectoryInfo)entry).EnumerateFileSystemInfos("*", AllEntries).All(child => IsOldAndUnused(child, cutoff));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private static bool IsInUse(FileInfo file)
    {
        try
        {
            using var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }
}
