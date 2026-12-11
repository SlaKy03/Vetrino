namespace Vetrino.App;

/// <summary>
/// Whether a change (a repair, or turning a startup item off or on) is running anywhere in the window.
/// Only one runs at a time, and while one runs the window does not close and does not restart, so a
/// Windows tool is never left running alone and every outcome reaches the log. Used on the window's thread only.
/// </summary>
internal static class RunningChange
{
    private static readonly List<Action> Stops = [];
    private static int _count;

    public static bool IsActive => _count > 0;

    /// <summary>
    /// Marks a change as running until the returned object is disposed. <paramref name="stop"/>, when the
    /// change has one, ends it early; it is used when Windows shuts down.
    /// </summary>
    public static IDisposable Begin(Action? stop = null)
    {
        _count++;
        if (stop is not null)
        {
            Stops.Add(stop);
        }

        return new Scope(stop);
    }

    /// <summary>Asks every running change that can be stopped to stop.</summary>
    public static void StopAll()
    {
        foreach (var stop in Stops.ToArray())
        {
            stop();
        }
    }

    private sealed class Scope(Action? stop) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _count--;
                if (stop is not null)
                {
                    Stops.Remove(stop);
                }
            }
        }
    }
}
