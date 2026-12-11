using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using Vetrino.Core.Localization;
using Vetrino.Core.Settings;

namespace Vetrino.App;

/// <summary>Starts Vetrino again with administrator rights, through the usual Windows prompt.</summary>
internal static class Elevation
{
    /// <summary>
    /// The simulation switch and the open page, kept up to date by the window. The new copy gets them as
    /// arguments: without them it would open with the simulation off, and the next click would be a real change.
    /// </summary>
    public static LaunchOptions Current { get; set; } = new();

    /// <summary>Starts the elevated copy and closes this one; returns why it could not (the user may have said no).</summary>
    public static string? RestartAsAdministrator()
    {
        // Shutdown closes the window even while a change runs, so it is refused here instead.
        if (RunningChange.IsActive)
        {
            return Text.Get(TextKeys.RepairsBusyWait);
        }

        try
        {
            var exe = Environment.ProcessPath ?? throw new InvalidOperationException();
            var start = new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" };
            foreach (var argument in Current.ToArguments())
            {
                start.ArgumentList.Add(argument);
            }

            Process.Start(start)?.Dispose();
            Application.Current.Shutdown();
            return null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return ex.Message;
        }
    }
}
