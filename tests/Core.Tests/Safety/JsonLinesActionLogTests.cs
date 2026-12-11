using System.Globalization;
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
    public void WhoRanIt_IsKeptAndOldLinesWithoutItStillRead()
    {
        var log = new JsonLinesActionLog(_temp.Path);
        var time = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
        var stamped = Entry(time, "a") with { User = @"CORP\tech", Computer = "PC-042", Version = "0.2.1" };
        File.WriteAllText(
            log.FileFor(time),
            "{\"time\":\"2026-12-08T10:00:00+00:00\",\"runId\":\"old\",\"action\":\"Clean\",\"mode\":\"Apply\",\"kind\":\"DeleteFile\",\"target\":\"b\",\"outcome\":\"Applied\",\"detail\":null}" + Environment.NewLine);

        log.Write(stamped);
        var entries = JsonLinesActionLog.ReadFile(log.FileFor(time));

        Assert.Equal(2, entries.Count);
        Assert.Null(entries[0].User);
        Assert.Null(entries[0].Computer);
        Assert.Equal(stamped, entries[1]);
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

    [Fact]
    public void FileNames_UseTheGregorianCalendarInAnyLanguage()
    {
        var log = new JsonLinesActionLog(_temp.Path);
        var time = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
        var previous = CultureInfo.CurrentCulture;
        try
        {
            // Thai uses the Buddhist calendar, where 2026 is 2569.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("th-TH");

            Assert.EndsWith("actions-2026-12-08.jsonl", log.FileFor(time), StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void ReadFile_WorksWhileARunIsWritingToTheFile()
    {
        var log = new JsonLinesActionLog(_temp.Path);
        var time = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
        log.Write(Entry(time, "a"));

        using (new FileStream(log.FileFor(time), FileMode.Append, FileAccess.Write, FileShare.Read))
        {
            Assert.Single(JsonLinesActionLog.ReadFile(log.FileFor(time)));
        }
    }

    [Fact]
    public void Write_WorksWhileTheFileIsBeingRead()
    {
        var log = new JsonLinesActionLog(_temp.Path);
        var time = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
        log.Write(Entry(time, "a"));

        using (new FileStream(log.FileFor(time), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            log.Write(Entry(time, "b"));
        }

        Assert.Equal(2, JsonLinesActionLog.ReadFile(log.FileFor(time)).Count);
    }

    [Fact]
    public void ReadFile_SkipsLinesWithMissingValues()
    {
        var log = new JsonLinesActionLog(_temp.Path);
        var time = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
        log.Write(Entry(time, "a"));
        File.AppendAllText(log.FileFor(time), "{\"time\":\"2026-12-08T10:00:00+00:00\",\"runId\":\"x\"}" + Environment.NewLine);
        File.AppendAllText(log.FileFor(time), "{\"time\":\"2026-12-08T10:00:00+00:00\",\"runId\":\"x\",\"action\":\"A\",\"mode\":\"Apply\",\"kind\":\"DeleteFile\",\"target\":null,\"outcome\":\"Applied\",\"detail\":null}" + Environment.NewLine);

        var entries = JsonLinesActionLog.ReadFile(log.FileFor(time));

        Assert.Equal(new[] { "a" }, entries.Select(e => e.Target));
    }
}
