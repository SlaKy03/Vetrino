using Vetrino.Core.Background;

namespace Vetrino.Core.Tests.Background;

public class BackgroundWorkTests
{
    [Fact]
    public async Task Run_ReturnsTheResultOfTheWork()
    {
        var result = await BackgroundWork.Run(_ => 42, TestContext.Current.CancellationToken);

        Assert.Equal(42, result);
    }

    [Fact]
    public async Task Run_UsesAThreadOfItsOwnAtALowPriority_ThatNeverKeepsTheProgramOpen()
    {
        var caller = Environment.CurrentManagedThreadId;

        var (thread, background, priority) = await BackgroundWork.Run(
            _ => (Environment.CurrentManagedThreadId, Thread.CurrentThread.IsBackground, Thread.CurrentThread.Priority),
            TestContext.Current.CancellationToken);

        Assert.NotEqual(caller, thread);
        Assert.True(background);
        Assert.Equal(ThreadPriority.BelowNormal, priority);
    }

    [Fact]
    public async Task Run_PassesTheTokenToTheWork()
    {
        using var source = new CancellationTokenSource();

        var received = await BackgroundWork.Run(token => token, source.Token);

        Assert.Equal(source.Token, received);
    }

    [Fact]
    public async Task Run_ATokenCancelledBeforehand_NeverRunsTheWork()
    {
        var ran = false;
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        var task = BackgroundWork.Run(_ =>
        {
            ran = true;
            return 1;
        }, source.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(task.IsCanceled);
        Assert.False(ran);
    }

    [Fact]
    public async Task Run_WorkThatStopsWhenCancelled_EndsCancelled()
    {
        using var source = new CancellationTokenSource();
        using var started = new ManualResetEventSlim();

        var task = BackgroundWork.Run<int>(token =>
        {
            started.Set();
            while (true)
            {
                token.ThrowIfCancellationRequested();
                Thread.Sleep(5);
            }
        }, source.Token);

        Assert.True(started.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(task.IsCanceled);
    }

    [Fact]
    public async Task Run_AFailureOfTheWork_ReachesTheCaller()
    {
        var task = BackgroundWork.Run<int>(_ => throw new InvalidOperationException("no network"), TestContext.Current.CancellationToken);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => task);

        Assert.Equal("no network", error.Message);
    }

    [Fact]
    public void Run_ChecksArguments()
    {
        Assert.Throws<ArgumentNullException>(() =>
        {
            _ = BackgroundWork.Run<int>(null!, TestContext.Current.CancellationToken);
        });
    }
}
