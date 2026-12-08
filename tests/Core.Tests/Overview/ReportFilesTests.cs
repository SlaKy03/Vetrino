using Vetrino.Core.Overview;
using Vetrino.Core.Overview.Report;
using Vetrino.Core.Tests.Safety;

namespace Vetrino.Core.Tests.Overview;

public sealed class ReportFilesTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void SuggestedName_HasComputerAndTimestamp()
    {
        var overview = OverviewCollector.Collect(new SampleSource(), new FixedClock());

        Assert.Equal("Vetrino-OFFICE-PC-20261208-2230.html", ReportFiles.SuggestedName(overview));
    }

    [Fact]
    public void SuggestedName_ReplacesCharactersThatAreNotAllowedInFileNames()
    {
        var overview = OverviewCollector.Collect(new SampleSource { ComputerName = "A/B*C" }, new FixedClock());

        var name = ReportFiles.SuggestedName(overview);

        Assert.DoesNotContain('/', name);
        Assert.DoesNotContain('*', name);
        Assert.StartsWith("Vetrino-A_B_C-", name, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_CreatesMissingFoldersAndWritesUtf8WithoutBom()
    {
        var path = _temp.Combine("a", "b", "report.html");

        ReportFiles.Save("<p>caffè ✓</p>", path);

        var bytes = File.ReadAllBytes(path);
        Assert.NotEqual(0xEF, bytes[0]);
        Assert.Equal("<p>caffè ✓</p>", File.ReadAllText(path));
    }

    [Fact]
    public void Save_NeverReplacesAnExistingFileByDefault()
    {
        var path = _temp.CreateFile("report.html", "old");

        Assert.ThrowsAny<IOException>(() => ReportFiles.Save("new", path));

        Assert.Equal("old", File.ReadAllText(path));
    }

    [Fact]
    public void Save_WithOverwrite_ReplacesTheFile()
    {
        var path = _temp.CreateFile("report.html", "old, and longer than the new text");

        ReportFiles.Save("new", path, overwrite: true);

        Assert.Equal("new", File.ReadAllText(path));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SampleSource.Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
