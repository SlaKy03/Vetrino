using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;

namespace Vetrino.Core.Tests.Safety;

public sealed class JsonLinesActionLogTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static ActionLogEntry Entry(DateTimeOffset time, string target, ChangeOutcome outcome = ChangeOutcome.Applied) =>
        new(time, "run1", "Remove leftovers", ExecutionMode.Apply, ChangeKind.DeleteFolder, target, outcome, "Backup: x.zip");

    [Fact]
    public void Write_ThenRead_ReturnsTheSameEntries()
    {
        var log = new JsonLinesActionLog(_temp.Path);
        var time = new DateTimeOffset(2026, 12, 8, 10, 30, 0, TimeSpan.FromHours(1));
        var first = Entry(time, @"C:\Temp\a");
        var second = Entry(time.AddMinutes(1), @"C:\Temp\b", ChangeOutcome.Failed);

        log.Write(first);
        log.Write(second);

        Assert.Equal(new[] { first, second }, JsonLinesActionLog.ReadFile(log.FileFor(time)));
    }

    [Fact]
    public void Write_CreatesTheFolderAndOneFilePerDay()
    {
        var folder = Path.Combine(_temp.Path, "Logs");
        var log = new JsonLinesActionLog(folder);
        var day1 = new DateTimeOffset(2026, 12, 8, 23, 0, 0, TimeSpan.Zero);

        log.Write(Entry(day1, "a"));
        log.Write(Entry(day1.AddHours(2), "b"));

        Assert.True(File.Exists(Path.Combine(folder, "actions-2026-12-08.jsonl")));
        Assert.True(File.Exists(Path.Combine(folder, "actions-2026-12-09.jsonl")));
    }

    [Fact]
    public void Lines_AreReadableJsonWithNamedValues()
    {
        var log = new JsonLinesActionLog(_temp.Path);
        var time = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

        log.Write(Entry(time, "a"));

        var line = Assert.Single(File.ReadAllLines(log.FileFor(time)));
        Assert.Contains("\"outcome\":\"Applied\"", line, StringComparison.Ordinal);
        Assert.Contains("\"kind\":\"DeleteFolder\"", line, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadFile_SkipsDamagedLines()
    {
        var log = new JsonLinesActionLog(_temp.Path);
        var time = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
        log.Write(Entry(time, "a"));
        File.AppendAllText(log.FileFor(time), "{ not json" + Environment.NewLine);
        log.Write(Entry(time, "b"));

        var entries = JsonLinesActionLog.ReadFile(log.FileFor(time));

        Assert.Equal(new[] { "a", "b" }, entries.Select(e => e.Target));
    }
}
