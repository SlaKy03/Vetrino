using Vetrino.Core.Overview;

namespace Vetrino.Core.Tests.Overview;

public class OverviewCollectorTests
{
    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class ListProgress : IProgress<OverviewSection>
    {
        public List<OverviewSection> Reported { get; } = [];

        public void Report(OverviewSection value) => Reported.Add(value);
    }

    [Fact]
    public void Collect_FillsEverySectionAndHasNoProblems()
    {
        var overview = OverviewCollector.Collect(new SampleSource(), new FixedTime(SampleSource.Now));

        Assert.NotNull(overview.Computer);
        Assert.NotNull(overview.Windows);
        Assert.NotNull(overview.Hardware);
        Assert.NotNull(overview.Memory);
        Assert.NotNull(overview.Disks);
        Assert.NotNull(overview.Startup);
        Assert.NotNull(overview.Security);
        Assert.Empty(overview.Problems);
        Assert.Equal(SampleSource.Now, overview.CollectedAt);
    }

    [Fact]
    public void Collect_AFailingSection_IsEmptyAndReportedWhileOthersStillWork()
    {
        var overview = OverviewCollector.Collect(new FailingSource());

        Assert.Null(overview.Windows);
        Assert.Null(overview.Disks);
        Assert.NotNull(overview.Computer);
        Assert.NotNull(overview.Security);
        Assert.Equal(2, overview.Problems.Count);
        Assert.Contains(overview.Problems, p => p.Section == OverviewSection.Windows && p.Message == "registry unavailable");
        Assert.Contains(overview.Problems, p => p.Section == OverviewSection.Disks && p.Message == "access denied");
    }

    [Fact]
    public void Collect_ReportsProgressInOrder()
    {
        var progress = new ListProgress();

        OverviewCollector.Collect(new SampleSource(), progress: progress);

        Assert.Equal(Enum.GetValues<OverviewSection>(), progress.Reported);
    }

    [Fact]
    public void Collect_NullSource_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => OverviewCollector.Collect(null!));
    }
}
