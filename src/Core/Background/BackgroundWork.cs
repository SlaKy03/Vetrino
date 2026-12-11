namespace Vetrino.Core.Background;

/// <summary>
/// Runs a read that nobody is waiting for on a thread of its own, at a low priority, so it never holds up the
/// window or the work of the user. A normal <c>Task.Run</c> would borrow a thread of the shared pool at the
/// normal priority.
/// </summary>
public static class BackgroundWork
{
    /// <summary>
    /// Runs <paramref name="work"/> on a new background thread (it never keeps the program open), below the normal
    /// priority and in <see cref="BackgroundMode"/>. The token is passed on so the work can stop early. When the
    /// token is cancelled before the work starts, the work never runs.
    /// </summary>
    public static Task<T> Run<T>(Func<CancellationToken, T> work, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(work);

        if (cancellation.IsCancellationRequested)
        {
            return Task.FromCanceled<T>(cancellation);
        }

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                cancellation.ThrowIfCancellationRequested();
                using var background = BackgroundMode.Enter();
                completion.SetResult(work(cancellation));
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                completion.SetCanceled(cancellation);
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        })
        {
            IsBackground = true,
            Priority = ThreadPriority.BelowNormal,
            Name = "Vetrino background read",
        };

        thread.Start();
        return completion.Task;
    }
}
