using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using Vetrino.Core.Localization;

namespace Vetrino.App;

/// <summary>Starts Vetrino again with administrator rights, through the usual Windows prompt.</summary>
internal static class Elevation
{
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
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" });
            Application.Current.Shutdown();
            return null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return ex.Message;
        }
    }
}
