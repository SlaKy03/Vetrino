namespace Vetrino.App;

/// <summary>
/// Whether a change (a repair, or turning a startup item off or on) is running anywhere in the window.
/// Only one runs at a time, and while one runs the window does not close and does not restart, so a
/// Windows tool is never left running alone and every outcome reaches the log. Used on the window's thread only.
/// </summary>
internal static class RunningChange
{
    private static int _count;

    public static bool IsActive => _count > 0;

    /// <summary>Marks a change as running until the returned object is disposed.</summary>
    public static IDisposable Begin()
    {
        _count++;
        return new Scope();
    }

    private sealed class Scope : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _count--;
            }
        }
    }
}
