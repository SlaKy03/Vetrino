using Vetrino.Core.Programs;

namespace Vetrino.Core.Tests.Programs;

public class UninstallWaitTests
{
    private readonly List<TimeSpan> _slept = [];

    private TimeSpan Waited => _slept.Aggregate(TimeSpan.Zero, (a, b) => a + b);

    [Fact]
    public void ProgramsStartedByTheUninstaller_AreWaitedForWhileTheProgramIsInstalled()
    {
        var running = 3u;

        // The last of three programs removes the entry as it ends: the third look finds the program gone.
        UninstallWait.Run(() => running > 0 ? running-- : 0, () => running == 0, _slept.Add);

        Assert.Equal(2, _slept.Count);
    }

    [Fact]
    public void ABrowserLeftOpenIsNotWaitedFor_OnceTheProgramIsGone()
    {
        var checks = 0;

        // One program (a browser with a survey) never ends; the program leaves the list after two looks.
        UninstallWait.Run(() => 1, () => ++checks > 2, _slept.Add);

        Assert.Equal(2, _slept.Count);
    }

    [Fact]
    public void AProgramStillListedAfterEverythingEnded_IsAskedAgainForAWhile()
    {
        var checks = 0;

        // A copy of the uninstaller escaped the watch and removes the program a few seconds later.
        UninstallWait.Run(() => 0, () => ++checks > 3, _slept.Add);

        Assert.Equal(3, _slept.Count);
    }

    [Fact]
    public void AProgramThatStaysListed_IsGivenUpOnAfterTheSettleTime()
    {
        UninstallWait.Run(null, () => false, _slept.Add);

        Assert.Equal(UninstallWait.Settle, Waited);
    }

    [Fact]
    public void AListThatCannotBeRead_IsNotTakenAsGone()
    {
        UninstallWait.Run(null, () => throw new IOException("busy"), _slept.Add);

        Assert.Equal(UninstallWait.Settle, Waited);
    }

    [Fact]
    public void WithoutAListToAsk_OnlyTheStartedProgramsAreWaitedFor()
    {
        var running = 2u;

        UninstallWait.Run(() => running > 0 ? running-- : 0, null, _slept.Add);

        Assert.Equal(2, _slept.Count);
    }
}
