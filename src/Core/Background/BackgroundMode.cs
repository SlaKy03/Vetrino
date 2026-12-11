using System.Runtime.InteropServices;

namespace Vetrino.Core.Background;

/// <summary>
/// Puts the calling thread in the background mode Windows offers for work nobody is waiting for: the thread gets
/// a lower processor, disk and memory priority, so the PC stays responsive while it reads. Only this thread is
/// affected, and only until the scope is disposed (on the same thread). Where Windows does not offer the mode,
/// or refuses it, the scope does nothing and the work simply runs at the normal priority.
/// </summary>
public sealed class BackgroundMode : IDisposable
{
    // Values of THREAD_MODE_BACKGROUND_BEGIN and THREAD_MODE_BACKGROUND_END for SetThreadPriority.
    private const int ModeBegin = 0x00010000;
    private const int ModeEnd = 0x00020000;

    private bool _active;

    private BackgroundMode(bool active) => _active = active;

    /// <summary>Whether the calling thread really is in background mode.</summary>
    public bool IsActive => _active;

    /// <summary>Starts the background mode on the calling thread. Dispose it on the same thread.</summary>
    public static BackgroundMode Enter() =>
        new(OperatingSystem.IsWindows() && SetThreadPriority(GetCurrentThread(), ModeBegin));

    public void Dispose()
    {
        if (!_active)
        {
            return;
        }

        _active = false;
        SetThreadPriority(GetCurrentThread(), ModeEnd);
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint GetCurrentThread();

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetThreadPriority(nint thread, int priority);
}
