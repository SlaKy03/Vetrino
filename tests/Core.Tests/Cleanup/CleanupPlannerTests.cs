using System.Globalization;
using Vetrino.Core.Cleanup;
using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Services;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Protection;
using Vetrino.Core.Tests.Repairs;
using Vetrino.Core.Tests.Safety;

namespace Vetrino.Core.Tests.Cleanup;

/// <summary>A Recycle Bin in memory.</summary>
internal sealed class FakeRecycleBin : IRecycleBin
{
    public RecycleBinContent? Content { get; set; } = new(2048, 3);

    public int Emptied { get; private set; }

    public RecycleBinContent? Query() => Content;

    public void Empty()
    {
        Emptied++;
        Content = new RecycleBinContent(0, 0);
    }
}

public sealed class CleanupPlannerTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

    private readonly TempFolder _temp = new();
    private readonly SafetyServices _safety;
    private readonly FakeRecycleBin _bin = new();
    private readonly FakeServices _services = new();

    public CleanupPlannerTests()
    {
        Directory.CreateDirectory(_temp.Combine("UserTemp"));
        Directory.CreateDirectory(_temp.Combine("Windows", "Temp"));
        Directory.CreateDirectory(_temp.Combine("Windows", "SoftwareDistribution", "Download"));
        _safety = SafetyServices.Create(_temp.Combine("Data"), new PathEnvironment { WindowsDirectory = _temp.Combine("Windows") }, new FakeRegistryStore());
    }

    public void Dispose() => _temp.Dispose();

    private RepairEnvironment Environment(bool administrator = true, bool restartPending = false) => new()
    {
        IsWindows = true,
        IsAdministrator = administrator,
        WindowsDirectory = _temp.Combine("Windows"),
        SystemDirectory = _temp.Combine("Windows", "System32"),
        UserTempDirectory = _temp.Combine("UserTemp"),
        WindowsTempDirectory = _temp.Combine("Windows", "Temp"),
        UpdateRestartPending = restartPending,
    };

    private CleanupPlanner Planner(bool administrator = true, bool restartPending = false) =>
        new(Environment(administrator, restartPending), _safety.Deleter, _safety.Backups, _bin, _services, new FixedTime(Now));

    private RunReport Run(CleanupPlanner planner, ExecutionMode mode, params CleanupArea[] areas) =>
        _safety.CreateRunner(new FakePrompt(true)).Run(planner.Plan(areas), mode);

    private string OldFile(string relative, int bytes = 10)
    {
        var path = _temp.CreateFile(relative, new string('x', bytes));
        var old = Now.UtcDateTime.AddDays(-5);
        File.SetCreationTimeUtc(path, old);
        File.SetLastWriteTimeUtc(path, old);
        return path;
    }

    private string BackupDay(int daysAgo)
    {
        var name = DateTime.Now.AddDays(-daysAgo).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var folder = Path.Combine(_safety.Backups.Directory, name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "item.zip"), new string('z', 100));
        return folder;
    }

    private string AgedFile(string folder, string name, int days)
    {
        var path = _temp.CreateFile(Path.Combine(folder, name), "temporary");
        var time = Now.UtcDateTime.AddDays(-days);
        File.SetCreationTimeUtc(path, time);
        File.SetLastWriteTimeUtc(path, time);
        return path;
    }

    [Fact]
    public void Plan_TempUntouchedForAWeek_IsDeletedWithoutABackup()
    {
        var path = AgedFile("UserTemp", "week-old.tmp", days: 10);

        var change = Assert.Single(Planner().Plan([CleanupArea.UserTemp]).Changes);
        var report = Run(Planner(), ExecutionMode.Apply, CleanupArea.UserTemp);

        Assert.IsAssignableFrom<IIrreversibleChange>(change);
        Assert.True(Assert.Single(report.Results).Outcome == ChangeOutcome.Applied, report.Results[0].Detail);
        Assert.False(File.Exists(path));
        Assert.False(
            Directory.Exists(_safety.Backups.Directory)
            && Directory.EnumerateFiles(_safety.Backups.Directory, "*.zip", SearchOption.AllDirectories).Any());
    }

    [Theory]
    [InlineData(@"C:\Users\ada\AppData\Local\Temp", true)]
    [InlineData(@"C:\Windows\TEMP\", true)]
    [InlineData(@"D:\tmp", true)]
    [InlineData(@"C:\Users\ada\Documents", false)]
    [InlineData(@"D:\Template", false)]
    public void OnlyTempFoldersByName_LoseTheBackup(string folder, bool isTemp) =>
        Assert.Equal(isTemp, Vetrino.Core.Safety.Deletion.DeleteOldTempItemChange.IsTempFolder(folder.Replace('\\', Path.DirectorySeparatorChar)));

    [Fact]
    public void Plan_TempUsedThisWeek_KeepsTheBackup()
    {
        AgedFile("UserTemp", "recent.tmp", days: 3);

        var change = Assert.Single(Planner().Plan([CleanupArea.UserTemp]).Changes);

        Assert.IsNotAssignableFrom<IIrreversibleChange>(change);
    }

    [Fact]
    public void Plan_AFolderThatIsNotATempFolder_AlwaysKeepsTheBackup()
    {
        Directory.CreateDirectory(_temp.Combine("Data files"));
        AgedFile("Data files", "report.xlsx", days: 30);
        var planner = new CleanupPlanner(
            Environment() with { UserTempDirectory = _temp.Combine("Data files") }, _safety.Deleter, _safety.Backups, _bin, _services, new FixedTime(Now));

        var change = Assert.Single(planner.Plan([CleanupArea.UserTemp]).Changes);

        Assert.IsNotAssignableFrom<IIrreversibleChange>(change);
    }

    [Fact]
    public void Apply_ATempFileUsedAfterTheList_IsLeftInPlace()
    {
        var path = AgedFile("UserTemp", "reused.tmp", days: 10);
        var plan = Planner().Plan([CleanupArea.UserTemp]);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow);

        var report = _safety.CreateRunner(new FakePrompt(true)).Run(plan, ExecutionMode.Apply);

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void Scan_UserTempCountsOnlyOldEntries()
    {
        OldFile(@"UserTemp\old.tmp", 100);
        _temp.CreateFile(@"UserTemp\new.tmp", "fresh");

        var area = Planner().Scan().Get(CleanupArea.UserTemp);

        Assert.Equal(1, area.Items);
        Assert.Equal(100, area.Bytes);
        Assert.True(area.CanClean);
    }

    [Fact]
    public void Scan_WithoutAdministratorRights_WindowsTempAndUpdatesCannotBeCleaned()
    {
        OldFile(@"Windows\Temp\old.tmp");

        var scan = Planner(administrator: false).Scan();

        Assert.NotNull(scan.Get(CleanupArea.WindowsTemp).Problem);
        Assert.NotNull(scan.Get(CleanupArea.UpdateDownloads).Problem);
        Assert.False(scan.Get(CleanupArea.WindowsTemp).CanClean);
    }

    [Fact]
    public void Scan_UpdatesWaitForThePendingRestart()
    {
        _temp.CreateFile(@"Windows\SoftwareDistribution\Download\abc\update.cab");

        var area = Planner(restartPending: true).Scan().Get(CleanupArea.UpdateDownloads);

        Assert.Contains("restart", area.Problem, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Scan_UpdatesCountEveryDownload()
    {
        _temp.CreateFile(@"Windows\SoftwareDistribution\Download\abc\update.cab", new string('u', 300));
        _temp.CreateFile(@"Windows\SoftwareDistribution\Download\loose.esd", new string('u', 50));

        var area = Planner().Scan().Get(CleanupArea.UpdateDownloads);

        Assert.Equal(2, area.Items);
        Assert.Equal(350, area.Bytes);
    }

    [Fact]
    public void Scan_RecycleBinIsWhatWindowsReports()
    {
        var area = Planner().Scan().Get(CleanupArea.RecycleBin);
        Assert.Equal(2048, area.Bytes);
        Assert.Equal(3, area.Items);

        _bin.Content = null;
        Assert.NotNull(Planner().Scan().Get(CleanupArea.RecycleBin).Problem);
    }

    [Fact]
    public void Scan_OldBackupsAreOnlyThoseOlderThanAWeek()
    {
        BackupDay(10);
        BackupDay(2);

        var area = Planner().Scan().Get(CleanupArea.OldBackups);

        Assert.Equal(1, area.Items);
        Assert.Equal(100, area.Bytes);
    }

    [Fact]
    public void Clean_UserTempKeepsABackup()
    {
        var file = OldFile(@"UserTemp\old.tmp");

        var report = Run(Planner(), ExecutionMode.Apply, CleanupArea.UserTemp);

        Assert.Equal(ChangeOutcome.Applied, Assert.Single(report.Results).Outcome);
        Assert.False(File.Exists(file));
        Assert.NotEmpty(Directory.EnumerateFiles(_safety.Backups.Directory, "*.zip", SearchOption.AllDirectories));
    }

    [Fact]
    public void Clean_UpdatesStopsTheServicesDeletesWithoutBackupAndStartsOnlyWhatWasRunning()
    {
        _services.Services["bits"] = new ServiceStatus(ServiceState.Stopped, false);
        var cab = _temp.CreateFile(@"Windows\SoftwareDistribution\Download\abc\update.cab");

        var report = Run(Planner(), ExecutionMode.Apply, CleanupArea.UpdateDownloads);

        Assert.Equal(
            [ChangeKind.StopService, ChangeKind.StopService, ChangeKind.DeleteFolder, ChangeKind.StartService],
            report.Results.Select(r => r.Kind).ToList());
        Assert.All(report.Results, r => Assert.Equal(ChangeOutcome.Applied, r.Outcome));
        Assert.False(File.Exists(cab));
        Assert.True(Directory.Exists(_temp.Combine("Windows", "SoftwareDistribution", "Download")));
        Assert.Equal("start wuauserv", _services.Calls[^1]);
        Assert.False(Directory.Exists(_safety.Backups.Directory) && Directory.EnumerateFiles(_safety.Backups.Directory, "*.zip", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public void Clean_UpdatesIsRefusedWhileARestartIsPending()
    {
        var cab = _temp.CreateFile(@"Windows\SoftwareDistribution\Download\abc\update.cab");

        var report = Run(Planner(restartPending: true), ExecutionMode.Apply, CleanupArea.UpdateDownloads);

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
        Assert.True(File.Exists(cab));
        Assert.Empty(_services.Calls);
    }

    [Fact]
    public void Clean_RecycleBinIsEmptiedByWindowsOnlyWhenApplied()
    {
        Run(Planner(), ExecutionMode.Simulate, CleanupArea.RecycleBin);
        Assert.Equal(0, _bin.Emptied);

        var report = Run(Planner(), ExecutionMode.Apply, CleanupArea.RecycleBin);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeKind.EmptyRecycleBin, result.Kind);
        Assert.Equal(ChangeOutcome.Applied, result.Outcome);
        Assert.Equal(1, _bin.Emptied);
    }

    [Fact]
    public void Clean_AnEmptyRecycleBinIsLeftAlone()
    {
        _bin.Content = new RecycleBinContent(0, 0);

        var report = Run(Planner(), ExecutionMode.Apply, CleanupArea.RecycleBin);

        Assert.Equal(ChangeOutcome.NotFound, Assert.Single(report.Results).Outcome);
        Assert.Equal(0, _bin.Emptied);
    }

    [Fact]
    public void Clean_OldBackupsRemovesOnlyOldDays()
    {
        var old = BackupDay(10);
        var recent = BackupDay(2);

        var report = Run(Planner(), ExecutionMode.Apply, CleanupArea.OldBackups);

        Assert.Equal(ChangeOutcome.Applied, Assert.Single(report.Results).Outcome);
        Assert.False(Directory.Exists(old));
        Assert.True(Directory.Exists(recent));
    }

    [Fact]
    public void RemoveDay_RefusesARecentDayAndAnythingElse()
    {
        var recent = BackupDay(1);
        var other = Path.Combine(_safety.Backups.Directory, "notes");
        Directory.CreateDirectory(other);
        var outside = _temp.Combine("UserTemp");

        Assert.Equal(ChangeOutcome.Blocked, _safety.Backups.RemoveDay(recent).Check().SkipOutcome);
        Assert.Equal(ChangeOutcome.Blocked, _safety.Backups.RemoveDay(other).Check().SkipOutcome);
        Assert.Equal(ChangeOutcome.Blocked, _safety.Backups.RemoveDay(outside).Check().SkipOutcome);
    }

    [Fact]
    public void DeleteCacheItem_RefusesAnythingOutsideAKnownCache()
    {
        var file = OldFile(@"UserTemp\keep.txt");

        Assert.Equal(ChangeOutcome.Blocked, _safety.Deleter.DeleteCacheItem(file, _temp.Combine("UserTemp")).Check().SkipOutcome);

        var download = _temp.Combine("Windows", "SoftwareDistribution", "Download");
        var deeper = _temp.CreateFile(@"Windows\SoftwareDistribution\Download\abc\deep.cab");
        Assert.Equal(ChangeOutcome.Blocked, _safety.Deleter.DeleteCacheItem(deeper, download).Check().SkipOutcome);
        Assert.True(_safety.Deleter.DeleteCacheItem(Path.GetDirectoryName(deeper)!, download).Check().IsReady);
    }

    [Fact]
    public void DeleteCacheItem_AFolderWithTheCacheNameOutsideWindows_IsNotTheCache()
    {
        var lookalike = _temp.Combine("UserTemp", "SoftwareDistribution", "Download");
        var file = _temp.CreateFile(@"UserTemp\SoftwareDistribution\Download\keep.cab");

        var check = _safety.Deleter.DeleteCacheItem(file, lookalike).Check();

        Assert.Equal(ChangeOutcome.Blocked, check.SkipOutcome);
        Assert.True(File.Exists(file));
    }

    [Fact]
    public void Plan_FollowsTheCatalogOrder()
    {
        OldFile(@"UserTemp\old.tmp");

        var plan = Planner().Plan([CleanupArea.RecycleBin, CleanupArea.UserTemp]);

        Assert.Equal([ChangeKind.DeleteFile, ChangeKind.EmptyRecycleBin], plan.Changes.Select(c => c.Kind).ToList());
    }

    [Fact]
    public void Removed_CountsOnlyTheChosenAreasAndNeverGoesBelowZero()
    {
        CleanupScan Scan(long temp, long bin) => new(
        [
            new(CleanupArea.UserTemp, temp, 1),
            new(CleanupArea.WindowsTemp, 0, 0),
            new(CleanupArea.UpdateDownloads, 0, 0),
            new(CleanupArea.RecycleBin, bin, 1),
            new(CleanupArea.OldBackups, 500, 1),
        ]);

        var before = Scan(temp: 1000, bin: 300);
        var after = Scan(temp: 1200, bin: 0);

        Assert.Equal(300, CleanupScan.Removed(before, after, [CleanupArea.UserTemp, CleanupArea.RecycleBin, CleanupArea.RecycleBin]));
    }
}
