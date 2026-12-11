using Vetrino.Core.Background;

namespace Vetrino.Core.Tests.Background;

public class BackgroundModeTests
{
    [Fact]
    public void Enter_NeverFails_AndTheScopeCanBeDisposedTwice()
    {
        var scope = BackgroundMode.Enter();

        scope.Dispose();
        scope.Dispose();

        Assert.False(scope.IsActive);
    }

    [Fact]
    public void Enter_OutsideWindows_DoesNothing()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Only where the mode does not exist");

        using var scope = BackgroundMode.Enter();

        Assert.False(scope.IsActive);
    }

    [Fact]
    public void Enter_OnWindows_CanBeStartedAgainAfterItEnded()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows thread priority");

        // The mode is per thread and has to be ended on it, so the test uses a thread of its own.
        var results = new List<bool>();
        var thread = new Thread(() =>
        {
            for (var i = 0; i < 2; i++)
            {
                using var scope = BackgroundMode.Enter();
                results.Add(scope.IsActive);
            }
        });
        thread.Start();
        thread.Join();

        Assert.Equal([true, true], results);
    }
}
