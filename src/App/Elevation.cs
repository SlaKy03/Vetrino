using System.ComponentModel;
using System.Diagnostics;
using System.Windows;

namespace Vetrino.App;

/// <summary>Starts Vetrino again with administrator rights, through the usual Windows prompt.</summary>
internal static class Elevation
{
    /// <summary>Starts the elevated copy and closes this one; returns why it could not (the user may have said no).</summary>
    public static string? RestartAsAdministrator()
    {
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
