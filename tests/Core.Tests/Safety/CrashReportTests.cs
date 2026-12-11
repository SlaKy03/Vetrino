using Vetrino.Core.Safety.Logging;

namespace Vetrino.Core.Tests.Safety;

public sealed class CrashReportTests
{
    private static readonly DateTimeOffset Time = new(2026, 12, 11, 15, 4, 5, TimeSpan.FromHours(1));

    private static Exception Thrown()
    {
        try
        {
            throw new InvalidOperationException("The list changed.", new IOException("inner reason"));
        }
        catch (InvalidOperationException ex)
        {
            return ex;
        }
    }

    [Fact]
    public void Describe_HasTheVersionTheTimeAndTheWholeError()
    {
        var text = CrashReport.Describe(Thrown(), Time, "0.2.1", "window");

        Assert.Contains("Vetrino 0.2.1", text, StringComparison.Ordinal);
        Assert.Contains("2026-12-11 15:04:05 +01:00", text, StringComparison.Ordinal);
        Assert.Contains("Where: window", text, StringComparison.Ordinal);
        Assert.Contains("The list changed.", text, StringComparison.Ordinal);
        Assert.Contains("inner reason", text, StringComparison.Ordinal);
        Assert.Contains(nameof(Thrown), text, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_WritesAFileNamedAfterTheTime()
    {
        using var folder = new TempFolder();

        var file = CrashReport.Save(Path.Combine(folder.Path, "Logs"), Thrown(), Time, "0.2.1", "window");

        Assert.NotNull(file);
        Assert.Equal("error-20261211-150405.txt", Path.GetFileName(file));
        Assert.Contains("The list changed.", File.ReadAllText(file), StringComparison.Ordinal);
    }

    [Fact]
    public void Save_NeverThrowsWhenTheFolderCannotBeUsed()
    {
        using var folder = new TempFolder();
        var blocked = Path.Combine(folder.Path, "taken");
        File.WriteAllText(blocked, "a file where the folder should be");

        Assert.Null(CrashReport.Save(blocked, Thrown(), Time, "0.2.1", "window"));
    }
}
