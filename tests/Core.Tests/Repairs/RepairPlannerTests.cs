using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Repairs.Services;
using Vetrino.Core.Safety;
using Vetrino.Core.Tests.Safety;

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
    public void ComponentStore_StoppingDuringTheScanEndsItAndSkipsTheRepair()
    {
        using var stop = new CancellationTokenSource();
        var executor = new FakeExecutor
        {
            Stopped = call =>
            {
                if (!call.Contains("ScanHealth", StringComparison.Ordinal))
                {
                    return null;
                }

                stop.Cancel();
                return new CommandStoppedException(timedOut: false, "Scanning 40%");
            },
        };
        using var fixture = new RepairFixture(executor: executor);

        var report = fixture.Safety.CreateRunner(new FakePrompt(true)).Run(fixture.Planner.Plan(RepairId.ComponentStore, new RepairRun(Stop: stop.Token)), ExecutionMode.Apply);

        Assert.Equal([ChangeOutcome.Applied, ChangeOutcome.Failed, ChangeOutcome.Blocked], report.Results.Select(r => r.Outcome));
        Assert.Contains("Stopped on request", report.Results[1].Detail, StringComparison.Ordinal);
        Assert.Contains("the repair was stopped", report.Results[2].Detail, StringComparison.Ordinal);
        Assert.Equal(2, executor.Calls.Count);
    }

    [Fact]
    public void ACommandThatRunsTooLongIsReportedWithItsLimit()
    {
        var executor = new FakeExecutor { Stopped = _ => new CommandStoppedException(timedOut: true, string.Empty) };
        using var fixture = new RepairFixture(executor: executor);

        var report = fixture.Run(RepairId.DnsCache, ExecutionMode.Apply);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Failed, result.Outcome);
        Assert.Contains("after 5 minutes", result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void QuickToolsGetMinutes_ScansOfWindowsGetHours()
    {
        _fixture.Run(RepairId.Network, ExecutionMode.Apply);
        _fixture.Run(RepairId.ComponentStore, ExecutionMode.Apply);

        Assert.Equal(
            [.. Enumerable.Repeat(CommandSpec.QuickLimit, 3), .. Enumerable.Repeat(CommandSpec.LongLimit, 3)],
            _fixture.Executor.Limits);
    }

    [Fact]
    public void ComponentStore_ARestartCodeIsDoneButSaysToRestart()
    {
        var executor = new FakeExecutor { Handler = call => call.StartsWith("dism.exe", StringComparison.Ordinal) ? new CommandResult(3010, "The operation completed successfully.") : null };
        using var fixture = new RepairFixture(executor: executor);

        var report = fixture.Run(RepairId.ComponentStore, ExecutionMode.Apply);

        Assert.Equal(3, report.Results.Count);
        Assert.All(report.Results, r =>
        {
            Assert.Equal(ChangeOutcome.Applied, r.Outcome);
            Assert.Contains("Restart Windows to finish.", r.Detail, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void ARestartCodeIsAFailureForAToolThatDoesNotUseIt()
    {
        var executor = new FakeExecutor { Handler = _ => new CommandResult(3010, string.Empty) };
        using var fixture = new RepairFixture(executor: executor);

        var report = fixture.Run(RepairId.DnsCache, ExecutionMode.Apply);

        Assert.Equal(ChangeOutcome.Failed, Assert.Single(report.Results).Outcome);
    }

    [Fact]
    public void WindowsUpdate_StartsAgainWhatDependsOnItsServices_EachOnce()
    {
        var services = new FakeServices();
        services.Services["AppIDSvc"] = new ServiceStatus(ServiceState.Running, false);
        services.Dependents["cryptSvc"] = ["AppIDSvc", "bits"];
        services.Dependents["bits"] = ["AppIDSvc"];
        using var fixture = new RepairFixture(services: services);

        var plan = fixture.Planner.Plan(RepairId.WindowsUpdate);

        // bits is one of the services the plan starts itself, so it is not started twice.
        Assert.Equal(
            ["wuauserv", "cryptSvc", "bits", "msiserver", "AppIDSvc"],
            plan.Changes.Where(c => c.Kind == ChangeKind.StartService).Select(c => c.Target));
    }

    [Fact]
    public void WindowsUpdate_StopsServicesThenRenamesThenStartsServices()
    {
        var plan = _fixture.Planner.Plan(RepairId.WindowsUpdate);

        var kinds = plan.Changes.Select(c => c.Kind).ToList();
        Assert.Equal(
            [.. Enumerable.Repeat(ChangeKind.StopService, 4), ChangeKind.RenameFolder, ChangeKind.RenameFolder, .. Enumerable.Repeat(ChangeKind.StartService, 4)],
            kinds);
        Assert.Equal("wuauserv", plan.Changes[0].Target);
        Assert.Equal("msiserver", plan.Changes[^1].Target);
        Assert.EndsWith("SoftwareDistribution", plan.Changes[4].Target, StringComparison.Ordinal);
        Assert.EndsWith("catroot2", plan.Changes[5].Target, StringComparison.Ordinal);
    }

    [Fact]
    public void WindowsUpdate_TreatsAServiceThatIsAlreadyStoppedAsFine()
    {
        var services = new FakeServices();
        foreach (var name in services.Services.Keys.ToList())
        {
            services.Services[name] = new ServiceStatus(ServiceState.Stopped, false);
        }

        using var fixture = new RepairFixture(services: services);
        fixture.Temp.CreateFile(@"Windows\SoftwareDistribution\a.txt");

        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Apply);

        Assert.False(report.HasFailures);
        Assert.All(report.Results.Where(r => r.Kind == ChangeKind.StopService), r => Assert.Equal("It was not running.", r.Detail));
        Assert.DoesNotContain(services.Calls, c => c.StartsWith("stop", StringComparison.Ordinal));
        Assert.Equal(4, services.Calls.Count(c => c.StartsWith("start", StringComparison.Ordinal)));
        Assert.True(Directory.Exists(fixture.Temp.Combine("Windows", "SoftwareDistribution.bak")));
    }

    [Fact]
    public void DnsCache_IsASingleCommand()
    {
        Assert.Equal(["ipconfig.exe /flushdns"], Targets(RepairId.DnsCache));
    }

    [Fact]
    public void Network_SavesTheSettingsThenClearsDnsThenResetsWinsockAndIp()
    {
        Assert.Equal(
        [
            "Network settings of 2 adapters, to a text file among the backups (set by hand on: Ethernet)",
            "ipconfig.exe /flushdns",
            "netsh.exe winsock reset",
            "netsh.exe int ip reset",
        ], Targets(RepairId.Network));
    }

    [Fact]
    public void Network_TheCopyHoldsEveryAdapterAndSaysWhichOnesAreSetByHand()
    {
        var report = _fixture.Run(RepairId.Network, ExecutionMode.Apply);

        var saved = report.Results[0];
        Assert.Equal(ChangeKind.SaveNetworkSettings, saved.Kind);
        Assert.Equal(ChangeOutcome.Applied, saved.Outcome);
        var file = Assert.Single(Directory.GetFiles(_fixture.Safety.Backups.Directory, "*.txt", SearchOption.AllDirectories));
        Assert.Contains(file, saved.Detail, StringComparison.Ordinal);
        var text = File.ReadAllText(file);
        Assert.Contains("Ethernet", text, StringComparison.Ordinal);
        Assert.Contains("set by hand (static)", text, StringComparison.Ordinal);
        Assert.Contains("192.168.1.50", text, StringComparison.Ordinal);
        Assert.Contains("192.168.1.10, 1.1.1.1", text, StringComparison.Ordinal);
        Assert.Contains("Wi-Fi", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Network_SettingsThatCannotBeReadAreNeverReset()
    {
        _fixture.NetworkSettings = null;

        var report = _fixture.Run(RepairId.Network, ExecutionMode.Apply);

        Assert.Equal(ChangeOutcome.Failed, report.Results[0].Outcome);
        Assert.All(report.Results.Skip(1), r => Assert.NotEqual(ChangeOutcome.Applied, r.Outcome));
        Assert.Empty(_fixture.Executor.Calls);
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
        Assert.Equal(4, report.Count(ChangeOutcome.Applied));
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
        var services = new FakeServices { Failure = call => call == "stop cryptSvc" ? new InvalidOperationException("Access is denied") : null };
        using var fixture = new RepairFixture(services: services);

        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Apply);

        Assert.Equal(1, report.Count(ChangeOutcome.Failed));
        Assert.Contains("start wuauserv", services.Calls);
    }

    [Fact]
    public void WindowsUpdate_RenamesNothingWhenAServiceCouldNotBeStopped()
    {
        var services = new FakeServices { Failure = call => call == "stop wuauserv" ? new InvalidOperationException("Access is denied") : null };
        using var fixture = new RepairFixture(services: services);

        var report = fixture.Run(RepairId.WindowsUpdate, ExecutionMode.Apply);

        Assert.DoesNotContain(report.Results, r => r.Kind == ChangeKind.RenameFolder && r.Outcome == ChangeOutcome.Applied);
        Assert.DoesNotContain("stop cryptSvc", services.Calls);
        Assert.Equal(4, report.Results.Count(r => r.Kind == ChangeKind.StartService && r.Outcome == ChangeOutcome.Applied));
        Assert.All(services.Services.Values, s => Assert.Equal(ServiceState.Running, s.State));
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
