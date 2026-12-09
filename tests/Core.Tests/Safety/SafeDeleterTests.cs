using System.IO.Compression;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Tests.Safety;

public sealed class SafeDeleterTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakeRegistryStore _registry = new();
    private readonly SafetyServices _services;

    public SafeDeleterTests()
    {
        var environment = new PathEnvironment
        {
            WindowsDirectory = _temp.Combine("Windows"),
            ProgramDirectories = [_temp.Combine("Program Files")],
            UsersDirectory = _temp.Combine("Users"),
            ProfileDirectories = [_temp.Combine("Users", "Anna")],
        };
        _services = SafetyServices.Create(_temp.Combine("Data"), environment, _registry);
    }

    public void Dispose() => _temp.Dispose();

    private RunReport Run(ExecutionMode mode, bool confirm, params string[] targets)
    {
        var runner = _services.CreateRunner(new FakePrompt(confirm));
        return runner.Run(_services.Deleter.Plan("Remove leftovers", targets), mode);
    }

    private string[] Backups(string pattern) =>
        Directory.Exists(_services.Backups.Directory)
            ? Directory.GetFiles(_services.Backups.Directory, pattern, SearchOption.AllDirectories)
            : [];

    [Fact]
    public void Simulate_KeepsTheFileAndMakesNoBackup()
    {
        var file = _temp.CreateFile(@"Program Files\Old Vendor\app.log");

        var report = Run(ExecutionMode.Simulate, true, file);

        Assert.True(File.Exists(file));
        Assert.Empty(Backups("*.zip"));
        Assert.Equal(ChangeOutcome.Simulated, Assert.Single(report.Results).Outcome);
    }

    [Fact]
    public void Apply_DeletesTheFileAfterAZipBackup()
    {
        var file = _temp.CreateFile(@"Program Files\Old Vendor\app.log", "hello");

        var report = Run(ExecutionMode.Apply, true, file);

        Assert.False(File.Exists(file));
        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Applied, result.Outcome);
        Assert.Equal(ChangeKind.DeleteFile, result.Kind);

        using var zip = ZipFile.OpenRead(Assert.Single(Backups("*.zip")));
        using var reader = new StreamReader(Assert.Single(zip.Entries).Open());
        Assert.Equal("hello", reader.ReadToEnd());
    }

    [Fact]
    public void Apply_DeletesAFolderWithReadOnlyFilesAndBacksUpEverything()
    {
        var folder = _temp.Combine("Program Files", "Old Vendor");
        _temp.CreateFile(@"Program Files\Old Vendor\a.txt");
        var readOnly = _temp.CreateFile(@"Program Files\Old Vendor\Sub\b.txt");
        Directory.CreateDirectory(Path.Combine(folder, "Empty"));
        File.SetAttributes(readOnly, FileAttributes.ReadOnly);

        var report = Run(ExecutionMode.Apply, true, folder);

        Assert.False(Directory.Exists(folder));
        Assert.True(Directory.Exists(_temp.Combine("Program Files")));
        Assert.Equal(ChangeKind.DeleteFolder, Assert.Single(report.Results).Kind);

        using var zip = ZipFile.OpenRead(Assert.Single(Backups("*.zip")));
        var names = zip.Entries.Select(e => e.FullName).ToList();
        Assert.Contains("Old Vendor/a.txt", names);
        Assert.Contains("Old Vendor/Sub/b.txt", names);
        Assert.Contains("Old Vendor/Empty/", names);
    }

    [Fact]
    public void Declined_DeletesNothing()
    {
        var file = _temp.CreateFile(@"Program Files\Old Vendor\app.log");

        var report = Run(ExecutionMode.Apply, false, file);

        Assert.True(File.Exists(file));
        Assert.True(report.WasCancelled);
    }

    [Fact]
    public void ProtectedFolders_AreBlockedEvenWhenConfirmed()
    {
        var system = _temp.CreateFile(@"Windows\System32\kernel.dll");
        var personal = _temp.CreateFile(@"Users\Anna\Documents\thesis.docx");
        var own = _temp.CreateFile(@"Data\Logs\actions.jsonl");

        var report = Run(ExecutionMode.Apply, true, system, personal, own, _temp.Combine("Program Files"));

        Assert.All(report.Results, r => Assert.Equal(ChangeOutcome.Blocked, r.Outcome));
        Assert.True(File.Exists(system));
        Assert.True(File.Exists(personal));
        Assert.True(File.Exists(own));
    }

    [Fact]
    public void MissingTarget_IsNotFound()
    {
        var report = Run(ExecutionMode.Apply, true, _temp.Combine("Program Files", "Nothing here"));

        Assert.Equal(ChangeOutcome.NotFound, Assert.Single(report.Results).Outcome);
    }

    [Fact]
    public void FailedBackup_LeavesTheFileInPlace()
    {
        var file = _temp.CreateFile(@"Program Files\Old Vendor\locked.log");

        RunReport report;
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            report = Run(ExecutionMode.Apply, true, file);
        }

        Assert.Equal(ChangeOutcome.Failed, Assert.Single(report.Results).Outcome);
        Assert.True(File.Exists(file));
        Assert.Empty(Backups("*.zip"));
    }

    [Fact]
    public void LinkInsideAFolder_IsRemovedWithoutTouchingItsTarget()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows links");

        var outside = _temp.CreateFile(@"Elsewhere\precious.txt");
        var folder = _temp.Combine("Program Files", "Old Vendor");
        Directory.CreateDirectory(folder);
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(folder, "link"), Path.GetDirectoryName(outside)!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Creating links needs administrator rights or developer mode.");
        }

        var report = Run(ExecutionMode.Apply, true, folder);

        Assert.Equal(ChangeOutcome.Applied, Assert.Single(report.Results).Outcome);
        Assert.False(Directory.Exists(folder));
        Assert.True(File.Exists(outside));
    }

    [Fact]
    public void APathThroughAFolderLink_IsBlocked()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows links");

        var thesis = _temp.CreateFile(@"Users\Anna\Documents\thesis.docx");
        var vendor = _temp.Combine("Program Files", "Old Vendor");
        Directory.CreateDirectory(vendor);
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(vendor, "docs"), Path.GetDirectoryName(thesis)!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Creating links needs administrator rights or developer mode.");
        }

        var report = Run(ExecutionMode.Apply, true, Path.Combine(vendor, "docs", "thesis.docx"));

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Blocked, result.Outcome);
        Assert.Contains("docs", result.Detail, StringComparison.Ordinal);
        Assert.True(File.Exists(thesis));
    }

    [Fact]
    public void RegistryKey_IsExportedThenDeleted()
    {
        _registry.Keys.Add(@"HKCU\Software\Old Vendor");
        _registry.Keys.Add(@"HKCU\Software\Old Vendor\Settings");

        var report = Run(ExecutionMode.Apply, true, @"HKEY_CURRENT_USER\Software\Old Vendor");

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Applied, result.Outcome);
        Assert.Equal(ChangeKind.DeleteRegistryKey, result.Kind);
        Assert.Equal(@"HKCU\Software\Old Vendor", result.Target);
        Assert.Empty(_registry.Keys);
        Assert.Single(Backups("*.reg"));
    }

    [Fact]
    public void RegistryKey_FailedExport_KeepsTheKey()
    {
        _registry.Keys.Add(@"HKCU\Software\Old Vendor");
        _registry.FailExport = true;

        var report = Run(ExecutionMode.Apply, true, @"HKCU\Software\Old Vendor");

        Assert.Equal(ChangeOutcome.Failed, Assert.Single(report.Results).Outcome);
        Assert.Contains(@"HKCU\Software\Old Vendor", _registry.Keys);
    }

    [Fact]
    public void RegistryKey_Protected_IsNeverExported()
    {
        _registry.Keys.Add(@"HKLM\SYSTEM\CurrentControlSet");

        var report = Run(ExecutionMode.Apply, true, @"HKLM\SYSTEM\CurrentControlSet");

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
        Assert.Empty(_registry.Exported);
    }

    [Fact]
    public void EveryRun_IsWrittenToTheLogFile()
    {
        var file = _temp.CreateFile(@"Program Files\Old Vendor\app.log");

        Run(ExecutionMode.Simulate, true, file);
        Run(ExecutionMode.Apply, true, file);

        var entries = Directory.GetFiles(_services.Log.Directory, "*.jsonl")
            .SelectMany(JsonLinesActionLog.ReadFile)
            .ToList();
        Assert.Equal(new[] { ChangeOutcome.Simulated, ChangeOutcome.Applied }, entries.Select(e => e.Outcome));
        var canonical = PathRules.Normalize(file, out _);
        Assert.All(entries, e => Assert.Equal(canonical, e.Target));
    }

    [Fact]
    public void BackupStore_GivesUniqueSafeNames()
    {
        var first = _services.Backups.NewFile(@"a\b:c", ".zip");
        var second = _services.Backups.NewFile(@"a\b:c", ".zip");

        Assert.NotEqual(first, second);
        Assert.StartsWith(_services.Backups.Directory, first, StringComparison.Ordinal);
        Assert.DoesNotContain(":", Path.GetFileName(first), StringComparison.Ordinal);
    }
}
