using System.IO.Compression;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Tests.Safety;

public sealed class RestoreBackupTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly SafetyServices _services;

    public RestoreBackupTests()
    {
        var environment = new PathEnvironment
        {
            WindowsDirectory = _temp.Combine("Windows"),
            ProgramDirectories = [_temp.Combine("Program Files")],
            UsersDirectory = _temp.Combine("Users"),
            ProfileDirectories = [_temp.Combine("Users", "Anna")],
        };
        _services = SafetyServices.Create(_temp.Combine("Data"), environment, new FakeRegistryStore());
    }

    public void Dispose() => _temp.Dispose();

    private RunReport Run(params IChange[] changes) =>
        _services.CreateRunner(new FakePrompt(true)).Run(new ActionPlan("Test", changes), ExecutionMode.Apply);

    // Deletes the target through the safe deleter and returns what the log says can be restored.
    private RestorableItem DeleteWithBackup(string target)
    {
        var report = _services.CreateRunner(new FakePrompt(true)).Run(_services.Deleter.Plan("Remove leftovers", [target]), ExecutionMode.Apply);
        Assert.True(Assert.Single(report.Results).Outcome == ChangeOutcome.Applied, report.Results[0].Detail);
        var entries = ActionHistory.LoadEntries(_services.Log, 1, DateTimeOffset.Now);
        return Assert.Single(RestorableItem.FromLog(entries, _services.Backups.Directory));
    }

    [Fact]
    public void ADeletedFolder_IsPutBackWithItsContent()
    {
        var folder = _temp.Combine("Program Files", "Old Vendor");
        _temp.CreateFile(Path.Combine("Program Files", "Old Vendor", "a.txt"), "first");
        _temp.CreateFile(Path.Combine("Program Files", "Old Vendor", "Sub", "b.txt"), "second");
        Directory.CreateDirectory(Path.Combine(folder, "Empty"));
        var item = DeleteWithBackup(folder);
        Assert.False(Directory.Exists(folder));

        var report = Run(_services.Deleter.Restore(item.ZipPath, item.Target));

        Assert.True(Assert.Single(report.Results).Outcome == ChangeOutcome.Applied, report.Results[0].Detail);
        Assert.Equal("first", File.ReadAllText(Path.Combine(folder, "a.txt")));
        Assert.Equal("second", File.ReadAllText(Path.Combine(folder, "Sub", "b.txt")));
        Assert.True(Directory.Exists(Path.Combine(folder, "Empty")));
    }

    [Fact]
    public void ADeletedFile_IsPutBack()
    {
        var file = _temp.CreateFile(Path.Combine("Program Files", "Old Vendor", "app.log"), "hello");
        var item = DeleteWithBackup(file);

        var report = Run(_services.Deleter.Restore(item.ZipPath, item.Target));

        Assert.Equal(ChangeOutcome.Applied, Assert.Single(report.Results).Outcome);
        Assert.Equal("hello", File.ReadAllText(file));
    }

    [Fact]
    public void SomethingInItsPlace_IsNeverOverwritten()
    {
        var file = _temp.CreateFile(Path.Combine("Program Files", "Old Vendor", "app.log"), "old");
        var item = DeleteWithBackup(file);
        File.WriteAllText(file, "new");

        var report = Run(_services.Deleter.Restore(item.ZipPath, item.Target));

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
        Assert.Equal("new", File.ReadAllText(file));
    }

    [Fact]
    public void AZipOutsideTheBackups_IsNotUsed()
    {
        var zip = _temp.Combine("elsewhere.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            archive.CreateEntry("app.log");
        }

        var target = _temp.Combine("Program Files", "Old Vendor", "app.log");
        var report = Run(_services.Deleter.Restore(zip, target));

        Assert.NotEqual(ChangeOutcome.Applied, Assert.Single(report.Results).Outcome);
        Assert.False(File.Exists(target));
    }

    [Fact]
    public void AnEntryThatLeavesThePlace_StopsTheRestore()
    {
        var day = Path.Combine(_services.Backups.Directory, "2026-12-11");
        Directory.CreateDirectory(day);
        var zip = Path.Combine(day, "Old Vendor.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            archive.CreateEntry("Old Vendor/");
            using var writer = new StreamWriter(archive.CreateEntry("Old Vendor/../../escaped.txt").Open());
            writer.Write("x");
        }

        var target = _temp.Combine("Program Files", "Old Vendor");
        var report = Run(_services.Deleter.Restore(zip, target));

        Assert.NotEqual(ChangeOutcome.Applied, Assert.Single(report.Results).Outcome);
        Assert.False(Directory.Exists(target));
        Assert.False(File.Exists(_temp.Combine("Program Files", "escaped.txt")));
    }

    [Fact]
    public void TheBackupIsFoundInTheDetailInAnyLanguage()
    {
        var backups = Path.Combine("C:", "Data", "Backups");
        var zip = Path.Combine(backups, "2026-12-11", "Old Vendor.zip");

        Assert.Equal(zip, RestorableItem.ZipIn($"Backup saved to {zip}", backups));
        Assert.Equal(zip, RestorableItem.ZipIn($"Backup salvato in {zip}. Solo il collegamento", backups));
        Assert.Null(RestorableItem.ZipIn("Deleted", backups));
        Assert.Null(RestorableItem.ZipIn(null, backups));
    }

    [Fact]
    public void OnlyRealDeletionsWithABackup_CanBeRestored()
    {
        var backups = Path.Combine("C:", "Data", "Backups");
        var zip = Path.Combine(backups, "2026-12-11", "a.zip");
        var now = new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);
        ActionLogEntry Entry(ChangeKind kind, ChangeOutcome outcome, ExecutionMode mode, string target, int minutes) =>
            new(now.AddMinutes(minutes), "run", "Clean", mode, kind, target, outcome, $"Backup saved to {zip}");

        var items = RestorableItem.FromLog(
        [
            Entry(ChangeKind.DeleteFile, ChangeOutcome.Applied, ExecutionMode.Apply, "older", 0),
            Entry(ChangeKind.DeleteFolder, ChangeOutcome.Applied, ExecutionMode.Apply, "newer", 5),
            Entry(ChangeKind.DeleteFile, ChangeOutcome.Simulated, ExecutionMode.Simulate, "simulated", 6),
            Entry(ChangeKind.DeleteFile, ChangeOutcome.Failed, ExecutionMode.Apply, "failed", 7),
            Entry(ChangeKind.DeleteRegistryKey, ChangeOutcome.Applied, ExecutionMode.Apply, "key", 8),
        ],
        backups);

        Assert.Equal(["newer", "older"], items.Select(i => i.Target));
    }
}
