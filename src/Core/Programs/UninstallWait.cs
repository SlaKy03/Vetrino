namespace Vetrino.Core.Programs;

/// <summary>
/// How long to wait after the uninstaller itself has ended. The programs it started (a copy of itself in a
/// temporary folder, a browser with a survey) are followed while the program is still installed; once it is
/// gone, nothing more is waited for. When it is still installed after everything ended, its copy may have escaped
/// the watch, so the list is asked again for a short while before the uninstall is called unfinished.
/// </summary>
public static class UninstallWait
{
    /// <summary>How often the programs and the list of installed programs are looked at.</summary>
    public static readonly TimeSpan Step = TimeSpan.FromSeconds(2);

    /// <summary>How long the list is asked again once nothing the uninstaller started is running.</summary>
    public static readonly TimeSpan Settle = TimeSpan.FromSeconds(60);

    /// <param name="activeProcesses">How many programs the uninstaller started are still running; null when they cannot be followed.</param>
    /// <param name="isGone">Whether the program has left the list of installed programs; null waits for every program the uninstaller started, and no more.</param>
    /// <param name="sleep">Waits for the given time.</param>
    public static void Run(Func<uint>? activeProcesses, Func<bool>? isGone, Action<TimeSpan> sleep)
    {
        ArgumentNullException.ThrowIfNull(sleep);

        while (activeProcesses is not null && activeProcesses() > 0)
        {
            if (isGone is not null && Gone(isGone))
            {
                return;
            }

            sleep(Step);
        }

        if (isGone is null)
        {
            return;
        }

        for (var waited = TimeSpan.Zero; waited < Settle; waited += Step)
        {
            if (Gone(isGone))
            {
                return;
            }

            sleep(Step);
        }
    }

    // A list that cannot be read now is not an answer: the wait goes on, and the change decides afterwards.
    private static bool Gone(Func<bool> isGone)
    {
        try
        {
            return isGone();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException)
        {
            return false;
        }
    }
}
