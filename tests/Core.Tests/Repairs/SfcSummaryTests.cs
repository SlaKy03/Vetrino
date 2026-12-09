using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Cbs;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Safety;
using Vetrino.Core.Tests.Safety;

namespace Vetrino.Core.Tests.Repairs;

public sealed class SfcSummaryTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 20, 30, 0, TimeSpan.Zero);

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static string Line(string text) => "2026-12-09 20:30:05, Info CSI 00000001 " + text;

    private static RunReport RunSfc(FakeCbsLog log)
    {
        using var fixture = new RepairFixture(time: new FixedTime(Now), cbsLog: log);
        return fixture.Run(RepairId.SystemFiles, ExecutionMode.Apply);
    }

    [Fact]
    public void Detail_ListsRepairedAndUnrepairedFiles()
    {
        var log = new FakeCbsLog
        {
            Lines =
            [
                Line("[SR] Repairing corrupted file [ml:1{1},l:2{1}]\"\\??\\C:\\Windows\\system32\"\\\"a.dll\" from store"),
                Line("[SR] Cannot repair member file [l:3{2}]\"b.dll\" of X, hash mismatch"),
            ],
        };

        var detail = Assert.Single(RunSfc(log).Results).Detail;

        Assert.Contains("a.dll", detail, StringComparison.Ordinal);
        Assert.Contains("b.dll", detail, StringComparison.Ordinal);
        Assert.Contains("Finished with exit code 0", detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Detail_SaysSoWhenTheLogListsNothing()
    {
        var detail = Assert.Single(RunSfc(new FakeCbsLog()).Results).Detail;

        Assert.Contains("lists no corrupted files", detail, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLogIsReadFromJustBeforeTheRun_InLocalTime()
    {
        var log = new FakeCbsLog();

        RunSfc(log);

        Assert.Equal(Now.ToLocalTime().DateTime.AddSeconds(-2), log.AskedSince);
    }

    [Fact]
    public void AnUnreadableLog_DoesNotFailTheRepair()
    {
        var report = RunSfc(new FakeCbsLog { Failure = new IOException("locked") });

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Applied, result.Outcome);
        Assert.Contains("locked", result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void WhenSfcFails_TheFailureStillListsTheFilesFromTheLog()
    {
        var executor = new FakeExecutor { Handler = _ => new CommandResult(1, "Windows Resource Protection found corrupt files but was unable to fix some of them.") };
        var log = new FakeCbsLog { Lines = [Line("[SR] Cannot repair member file [l:3{2}]\"b.dll\" of X, hash mismatch")] };
        using var fixture = new RepairFixture(executor: executor, time: new FixedTime(Now), cbsLog: log);

        var result = Assert.Single(fixture.Run(RepairId.SystemFiles, ExecutionMode.Apply).Results);

        Assert.Equal(ChangeOutcome.Failed, result.Outcome);
        Assert.Contains("unable to fix", result.Detail, StringComparison.Ordinal);
        Assert.Contains("b.dll", result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Simulation_DoesNotReadTheLog()
    {
        var log = new FakeCbsLog();
        using var fixture = new RepairFixture(cbsLog: log);

        fixture.Run(RepairId.SystemFiles, ExecutionMode.Simulate);

        Assert.Null(log.AskedSince);
    }

    [Fact]
    public void ManyFiles_AreCutAfterTenNames()
    {
        var lines = Enumerable.Range(1, 13).Select(i => Line($"[SR] Cannot repair member file [l:1{{1}}]\"f{i}.dll\" of X")).ToArray();

        var detail = Assert.Single(RunSfc(new FakeCbsLog { Lines = lines }).Results).Detail;

        Assert.Contains("f10.dll", detail, StringComparison.Ordinal);
        Assert.DoesNotContain("f11.dll", detail, StringComparison.Ordinal);
        Assert.Contains("3 more", detail, StringComparison.Ordinal);
    }

    [Fact]
    public void FileReader_KeepsOnlySrLinesFromTheStartTime()
    {
        var path = _temp.CreateFile(
            "CBS.log",
            string.Join(
                '\n',
                "2026-12-09 19:00:00, Info CSI 1 [SR] Cannot repair member file [l:1{1}]\"old.dll\" of X",
                "2026-12-09 20:30:03, Info CBS Something else",
                "2026-12-09 20:30:04, Info CSI 2 [SR] Cannot repair member file [l:1{1}]\"new.dll\" of X",
                "continuation line without a time [SR]"));

        var lines = new FileCbsLogReader(path).ReadSince(new DateTime(2026, 12, 9, 20, 29, 58));

        Assert.Equal(["2026-12-09 20:30:04, Info CSI 2 [SR] Cannot repair member file [l:1{1}]\"new.dll\" of X"], lines);
    }

    [Fact]
    public void FileReader_MissingFile_ThrowsAnIoException()
    {
        var reader = new FileCbsLogReader(_temp.Combine("missing.log"));

        Assert.ThrowsAny<IOException>(() => reader.ReadSince(DateTime.MinValue));
    }
}
