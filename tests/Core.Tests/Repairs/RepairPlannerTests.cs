using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Tests.Repairs;

public sealed class RepairPlannerTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 20, 30, 0, TimeSpan.Zero);

    private readonly RepairFixture _fixture = new(time: new FixedTime(Now));

    public void Dispose() => _fixture.Dispose();

    private string[] Targets(RepairId id) => [.. _fixture.Planner.Plan(id).Changes.Select(c => c.Target)];

    [Fact]
    public void SystemFiles_IsTheSystemFileChecker()
    {
        Assert.Equal(["sfc.exe /scannow"], Targets(RepairId.SystemFiles));
    }

    [Fact]
    public void ComponentStore_CheckScanThenRestore()
    {
        Assert.Equal(
        [
            "dism.exe /Online /Cleanup-Image /CheckHealth",
            "dism.exe /Online /Cleanup-Image /ScanHealth",
            "dism.exe /Online /Cleanup-Image /RestoreHealth",
        ], Targets(RepairId.ComponentStore));
    }

    [Fact]
    public void WindowsUpdate_StopsServicesThenRenamesThenStartsServices()
    {
        var plan = _fixture.Planner.Plan(RepairId.WindowsUpdate);

        var kinds = plan.Changes.Select(c => c.Kind).ToList();
        Assert.Equal(
            [.. Enumerable.Repeat(ChangeKind.RunCommand, 4), ChangeKind.RenameFolder, ChangeKind.RenameFolder, .. Enumerable.Repeat(ChangeKind.RunCommand, 4)],
            kinds);
        Assert.Equal("net.exe stop wuauserv /y", plan.Changes[0].Target);
        Assert.Equal("net.exe start msiserver", plan.Changes[^1].Target);
        Assert.EndsWith("SoftwareDistribution", plan.Changes[4].Target, StringComparison.Ordinal);
        Assert.EndsWith("catroot2", plan.Changes[5].Target, StringComparison.Ordinal);
    }

    [Fact]
    public void WindowsUpdate_TreatsAServiceThatIsAlreadyStoppedAsFine()
    {
        var executor = new FakeExecutor { Handler = call => call.StartsWith("net.exe", StringComparison.Ordinal) ? new CommandResult(2, "not started") : null };
        using var fixture = new RepairFixture(executor: executor);
        fixture.Temp.CreateFile(@"Windows\SoftwareDistribution\a.txt");

        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Apply);

        Assert.False(report.HasFailures);
        Assert.Equal(8, report.Results.Count(r => r.Kind == ChangeKind.RunCommand && r.Outcome == ChangeOutcome.Applied));
        Assert.True(Directory.Exists(fixture.Temp.Combine("Windows", "SoftwareDistribution.bak")));
    }

    [Fact]
    public void DnsCache_IsASingleCommand()
    {
        Assert.Equal(["ipconfig.exe /flushdns"], Targets(RepairId.DnsCache));
    }

    [Fact]
    public void Network_ClearsDnsThenResetsWinsockAndIp()
    {
        Assert.Equal(["ipconfig.exe /flushdns", "netsh.exe winsock reset", "netsh.exe int ip reset"], Targets(RepairId.Network));
    }

    [Fact]
    public void EveryPlan_HasTheTitleOfItsRepair()
    {
        foreach (var info in RepairCatalog.All)
        {
            Assert.Equal(info.Title, _fixture.Planner.Plan(info.Id).Title);
        }
    }

    [Fact]
    public void Simulation_RunsNothing()
    {
        Directory.CreateDirectory(_fixture.Temp.Combine("Windows", "SoftwareDistribution"));
        Directory.CreateDirectory(_fixture.Temp.Combine("Windows", "System32", "catroot2"));

        foreach (var info in RepairCatalog.All)
        {
            var report = _fixture.Run(info.Id, ExecutionMode.Simulate);

            Assert.All(report.Results, r => Assert.Equal(ChangeOutcome.Simulated, r.Outcome));
        }

        Assert.True(Directory.Exists(_fixture.Temp.Combine("Windows", "SoftwareDistribution")));

        Assert.Empty(_fixture.Executor.Calls);
    }

    [Fact]
    public void Apply_AsksForConfirmationAndDoesNothingWhenDeclined()
    {
        var report = _fixture.Run(RepairId.SystemFiles, ExecutionMode.Apply, confirm: false);

        Assert.True(report.WasCancelled);
        Assert.Empty(_fixture.Executor.Calls);
    }

    [Fact]
    public void Apply_RunsTheCommandsInOrderAndLogsThem()
    {
        var report = _fixture.Run(RepairId.Network, ExecutionMode.Apply);

        Assert.Equal(["ipconfig.exe /flushdns", "netsh.exe winsock reset", "netsh.exe int ip reset"], _fixture.Executor.Calls);
        Assert.Equal(3, report.Count(ChangeOutcome.Applied));
        var logged = Vetrino.Core.Safety.Logging.JsonLinesActionLog.ReadFile(_fixture.Safety.Log.FileFor(DateTimeOffset.Now));
        Assert.Equal(3, logged.Count(e => e.Kind == ChangeKind.RunCommand && e.Outcome == ChangeOutcome.Applied));
    }

    [Fact]
    public void WithoutAdministratorRights_NoCommandRuns()
    {
        using var fixture = new RepairFixture(administrator: false);

        var report = fixture.Run(RepairId.SystemFiles, ExecutionMode.Apply);

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
        Assert.Empty(fixture.Executor.Calls);
    }

    [Fact]
    public void ARepairKeepsGoingAfterAFailure_SoServicesAreStartedAgain()
    {
        var executor = new FakeExecutor { Handler = call => call.Contains("stop cryptSvc", StringComparison.Ordinal) ? new CommandResult(5, "Access denied") : null };
        using var fixture = new RepairFixture(executor: executor);

        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Apply);

        Assert.Equal(1, report.Count(ChangeOutcome.Failed));
        Assert.Contains("net.exe start wuauserv", executor.Calls);
    }

    // Files made by a test are new on the real clock, so both of their times are set.
    private static void Age(string path, DateTime timeUtc)
    {
        if (Directory.Exists(path))
        {
            Directory.SetCreationTimeUtc(path, timeUtc);
            Directory.SetLastWriteTimeUtc(path, timeUtc);
        }
        else
        {
            File.SetCreationTimeUtc(path, timeUtc);
            File.SetLastWriteTimeUtc(path, timeUtc);
        }
    }

    private void AgeAll(string relativeFolder, DateTime timeUtc)
    {
        var folder = _fixture.Temp.Combine(relativeFolder.Split('\\'));
        foreach (var path in Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories))
        {
            Age(path, timeUtc);
        }
    }

    [Fact]
    public void TempFiles_ListsOnlyOldEntriesThatAreNotInUse()
    {
        _fixture.Temp.CreateFile(@"UserTemp\old.tmp");
        _fixture.Temp.CreateFile(@"UserTemp\old folder\a.tmp");
        _fixture.Temp.CreateFile(@"UserTemp\new.tmp");
        var busy = _fixture.Temp.CreateFile(@"UserTemp\busy.tmp");
        AgeAll("UserTemp", Now.UtcDateTime.AddDays(-3));
        Age(_fixture.Temp.Combine("UserTemp", "new.tmp"), Now.UtcDateTime);

        using var lockStream = new FileStream(busy, FileMode.Open, FileAccess.Read, FileShare.None);

        var names = Targets(RepairId.TempFiles).Select(Path.GetFileName).Order().ToArray();

        Assert.Equal(["old folder", "old.tmp"], names);
    }

    [Fact]
    public void TempFiles_KeepsAnOldFolderWithSomethingNewInside()
    {
        _fixture.Temp.CreateFile(@"UserTemp\setup\old.cab");
        _fixture.Temp.CreateFile(@"UserTemp\setup\deep\new.dll");
        AgeAll("UserTemp", Now.UtcDateTime.AddDays(-3));
        Age(_fixture.Temp.Combine("UserTemp", "setup", "deep", "new.dll"), Now.UtcDateTime.AddHours(-1));

        Assert.Empty(_fixture.Planner.Plan(RepairId.TempFiles).Changes);
    }

    [Fact]
    public void TempFiles_KeepsAnOldFolderWithAFileInUseInside()
    {
        var busy = _fixture.Temp.CreateFile(@"UserTemp\app\busy.log");
        AgeAll("UserTemp", Now.UtcDateTime.AddDays(-3));

        using var lockStream = new FileStream(busy, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Empty(_fixture.Planner.Plan(RepairId.TempFiles).Changes);
    }

    [Fact]
    public void TempFiles_KeepsAFileUnpackedTodayWithAnOldChangeTime()
    {
        var unpacked = _fixture.Temp.CreateFile(@"UserTemp\unpacked.dll");
        File.SetCreationTimeUtc(unpacked, Now.UtcDateTime.AddMinutes(-5));
        File.SetLastWriteTimeUtc(unpacked, Now.UtcDateTime.AddYears(-2));

        Assert.Empty(_fixture.Planner.Plan(RepairId.TempFiles).Changes);
    }

    [Fact]
    public void TempFiles_NeverTouchesTheFolderWhereDotNetUnpacksPrograms()
    {
        var unpacked = _fixture.Temp.CreateFile(@"UserTemp\.net\Vetrino\abc\Native.dll");
        Directory.SetLastWriteTimeUtc(_fixture.Temp.Combine("UserTemp", ".net"), Now.UtcDateTime.AddDays(-30));
        File.SetLastWriteTimeUtc(unpacked, Now.UtcDateTime.AddDays(-30));

        Assert.Empty(_fixture.Planner.Plan(RepairId.TempFiles).Changes);
    }

    [Fact]
    public void TempFiles_DeletesThroughSafeDeletionWithABackup()
    {
        var oldFile = _fixture.Temp.CreateFile(@"UserTemp\old.tmp", "data");
        Age(oldFile, Now.UtcDateTime.AddDays(-2));

        var report = _fixture.Run(RepairId.TempFiles, ExecutionMode.Apply);

        Assert.False(File.Exists(oldFile));
        Assert.Contains(".zip", Assert.Single(report.Results).Detail, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void TempFiles_CleansWindowsTempOnlyWithAdministratorRights(bool administrator, int expected)
    {
        using var fixture = new RepairFixture(administrator, time: new FixedTime(Now));
        var file = fixture.Temp.CreateFile(@"Windows\Temp\old.tmp");
        Age(file, Now.UtcDateTime.AddDays(-2));

        var plan = fixture.Planner.Plan(RepairId.TempFiles);

        Assert.Equal(expected, plan.Changes.Count);
    }

    [Fact]
    public void TempFiles_WithNothingOldIsAnEmptyPlan()
    {
        _fixture.Temp.CreateFile(@"UserTemp\fresh.tmp");
        File.SetLastWriteTimeUtc(_fixture.Temp.Combine("UserTemp", "fresh.tmp"), Now.UtcDateTime);

        Assert.Empty(_fixture.Planner.Plan(RepairId.TempFiles).Changes);
    }
}
