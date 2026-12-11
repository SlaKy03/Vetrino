using Vetrino.Core.Cleanup.Windows;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Services;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;

namespace Vetrino.Core.Cleanup;

/// <summary>
/// Measures the space each <see cref="CleanupArea"/> takes and builds the <see cref="ActionPlan"/> that frees it.
/// Like every plan it only lists changes: simulation, confirmation and the log are done by <see cref="ActionRunner"/>.
/// Temporary files go through <see cref="SafeDeleter"/> with a backup; the Windows Update downloads, the Recycle
/// Bin and old backups of Vetrino are removed without one, each through its own narrow change.
/// </summary>
public sealed class CleanupPlanner
{
    /// <summary>Windows Update services stopped while its downloads are removed, so no file is in use.</summary>
    private static readonly string[] UpdateServices = ["wuauserv", "bits"];

    private readonly RepairEnvironment _environment;
    private readonly SafeDeleter _deleter;
    private readonly BackupStore _backups;
    private readonly IRecycleBin _bin;
    private readonly IServiceControl _services;
    private readonly TimeProvider _time;

    public CleanupPlanner(
        RepairEnvironment environment,
        SafeDeleter deleter,
        BackupStore backups,
        IRecycleBin? bin = null,
        IServiceControl? services = null,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(deleter);
        ArgumentNullException.ThrowIfNull(backups);

        _environment = environment;
        _deleter = deleter;
        _backups = backups;
        _bin = bin ?? new UnavailableRecycleBin();
        _services = services ?? new UnavailableServiceControl();
        _time = time ?? TimeProvider.System;
    }

    /// <summary>A planner for the running system, deleting through the given safety services.</summary>
    public static CleanupPlanner CreateDefault(SafetyServices safety)
    {
        ArgumentNullException.ThrowIfNull(safety);
        IRecycleBin bin = OperatingSystem.IsWindows() ? new WindowsRecycleBin() : new UnavailableRecycleBin();
        IServiceControl services = OperatingSystem.IsWindows() ? new WindowsServiceControl() : new UnavailableServiceControl();
        return new CleanupPlanner(RepairEnvironment.FromSystem(), safety.Deleter, safety.Backups, bin, services);
    }

    private DateTime TempCutoff => _time.GetUtcNow().UtcDateTime - TempRules.Age;

    /// <summary>Measures every area. Reads only: nothing is changed. Can take a while on a large Temp folder.</summary>
    public CleanupScan Scan() => new([.. CleanupCatalog.All.Select(info => Measure(info.Area))]);

    /// <summary>The plan that cleans the chosen areas, in the order of <see cref="CleanupCatalog.All"/>.</summary>
    public ActionPlan Plan(IEnumerable<CleanupArea> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);
        var chosen = areas.ToHashSet();
        var changes = CleanupCatalog.All.Where(a => chosen.Contains(a.Area)).SelectMany(a => Changes(a.Area));
        return new ActionPlan(Text.Get(TextKeys.CleanupPlanTitle), changes);
    }

    private CleanupAreaScan Measure(CleanupArea area)
    {
        try
        {
            return area switch
            {
                CleanupArea.UserTemp => MeasureEntries(area, TempRules.RemovableEntries(_environment.UserTempDirectory, TempCutoff)),
                CleanupArea.WindowsTemp => Problem(area) is { } admin
                    ? new CleanupAreaScan(area, 0, 0, admin)
                    : MeasureEntries(area, TempRules.RemovableEntries(_environment.WindowsTempDirectory, TempCutoff)),
                CleanupArea.UpdateDownloads => Problem(area) is { } update
                    ? new CleanupAreaScan(area, 0, 0, update)
                    : MeasureEntries(area, UpdateDownloads()),
                CleanupArea.RecycleBin => MeasureBin(),
                CleanupArea.OldBackups => MeasureBackups(),
                _ => throw new ArgumentOutOfRangeException(nameof(area), area, null),
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return new CleanupAreaScan(area, 0, 0, Text.Format(TextKeys.CleanupUnreadable, ex.Message));
        }
    }

    // Why an area cannot be cleaned at all right now, or null.
    private string? Problem(CleanupArea area)
    {
        if (!_environment.IsWindows && area is CleanupArea.WindowsTemp or CleanupArea.UpdateDownloads or CleanupArea.RecycleBin)
        {
            return Text.Get(TextKeys.SafetyReasonNotWindows);
        }

        if (!_environment.IsAdministrator && area is CleanupArea.WindowsTemp or CleanupArea.UpdateDownloads)
        {
            return Text.Get(TextKeys.SafetyReasonNeedsAdmin);
        }

        return area == CleanupArea.UpdateDownloads && _environment.UpdateRestartPending
            ? Text.Get(TextKeys.CleanupUpdatesRestartPending)
            : null;
    }

    private static CleanupAreaScan MeasureEntries(CleanupArea area, IEnumerable<FileSystemInfo> entries)
    {
        long bytes = 0;
        long items = 0;
        foreach (var entry in entries)
        {
            bytes += SpaceMeter.SizeOf(entry);
            items++;
        }

        return new CleanupAreaScan(area, bytes, items);
    }

    private CleanupAreaScan MeasureBin()
    {
        if (Problem(CleanupArea.RecycleBin) is { } problem)
        {
            return new CleanupAreaScan(CleanupArea.RecycleBin, 0, 0, problem);
        }

        return _bin.Query() is { } content
            ? new CleanupAreaScan(CleanupArea.RecycleBin, content.Bytes, content.Items)
            : new CleanupAreaScan(CleanupArea.RecycleBin, 0, 0, Text.Get(TextKeys.CleanupBinUnreadable));
    }

    private CleanupAreaScan MeasureBackups()
    {
        var old = OldBackupDays();
        return new CleanupAreaScan(CleanupArea.OldBackups, old.Sum(d => d.Bytes), old.Count);
    }

    private List<BackupDay> OldBackupDays() => [.. _backups.Days().Where(d => _backups.IsOld(d.Day))];

    private IEnumerable<FileSystemInfo> UpdateDownloads()
    {
        var folder = _environment.UpdateDownloadDirectory;
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            return [];
        }

        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = 0 };
        return new DirectoryInfo(folder).EnumerateFileSystemInfos("*", options);
    }

    private IEnumerable<IChange> Changes(CleanupArea area)
    {
        if (Problem(area) is { } problem)
        {
            var target = area switch
            {
                CleanupArea.WindowsTemp => _environment.WindowsTempDirectory,
                CleanupArea.UpdateDownloads => _environment.UpdateDownloadDirectory,
                _ => Text.Get(TextKeys.CleanupBinTitle),
            };
            var kind = area == CleanupArea.RecycleBin ? ChangeKind.EmptyRecycleBin : ChangeKind.DeleteFolder;
            return [new RefusedChange(kind, target, problem)];
        }

        return area switch
        {
            CleanupArea.UserTemp => TempRules.RemovableEntries(_environment.UserTempDirectory, TempCutoff).Select(e => _deleter.DeletePath(e.FullName)).ToList(),
            CleanupArea.WindowsTemp => TempRules.RemovableEntries(_environment.WindowsTempDirectory, TempCutoff).Select(e => _deleter.DeletePath(e.FullName)).ToList(),
            CleanupArea.UpdateDownloads => UpdateDownloadChanges(),
            CleanupArea.RecycleBin => [new EmptyRecycleBinChange(_bin, _environment)],
            CleanupArea.OldBackups => [.. OldBackupDays().Select(d => _backups.RemoveDay(d.Path))],
            _ => throw new ArgumentOutOfRangeException(nameof(area), area, null),
        };
    }

    // The services are stopped first, so no download is in use, and only the ones that were running are started
    // again afterwards: the PC is left as it was found.
    private List<IChange> UpdateDownloadChanges()
    {
        var items = UpdateDownloads().Select(e => _deleter.DeleteCacheItem(e.FullName, _environment.UpdateDownloadDirectory)).ToList();
        if (items.Count == 0)
        {
            return [];
        }

        var running = UpdateServices.Where(s => _services.GetStatus(s)?.State == ServiceState.Running).ToList();
        var changes = new List<IChange>();
        changes.AddRange(UpdateServices.Select(s => ServiceChange.Stop(s, _services, _environment)));
        changes.AddRange(items);
        changes.AddRange(running.AsEnumerable().Reverse().Select(s => ServiceChange.Start(s, _services, _environment)));
        changes.AddRange(ServiceChange.StartDependents(UpdateServices, _services, _environment));
        return changes;
    }
}
