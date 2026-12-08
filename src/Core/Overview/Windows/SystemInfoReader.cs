using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using Microsoft.Win32;

namespace Vetrino.Core.Overview.Windows;

/// <summary>Reads the computer and Windows sections.</summary>
[SupportedOSPlatform("windows")]
internal static class SystemInfoReader
{
    private const string CurrentVersionKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    public static ComputerInfo ReadComputer()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var isAdmin = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);

        var system = Wmi.TryQuery("SELECT Manufacturer, Model, Domain FROM Win32_ComputerSystem").FirstOrDefault();
        var bios = Wmi.TryQuery("SELECT SerialNumber FROM Win32_BIOS").FirstOrDefault();

        return new ComputerInfo(
            Environment.MachineName,
            $"{Environment.UserDomainName}\\{Environment.UserName}",
            isAdmin,
            system?.GetString("Manufacturer"),
            system?.GetString("Model"),
            bios?.GetString("SerialNumber"),
            system?.GetString("Domain"));
    }

    public static WindowsInfo ReadWindows()
    {
        using var key = Registry.LocalMachine.OpenSubKey(CurrentVersionKey)
            ?? throw new InvalidOperationException("The Windows version key is missing.");

        var buildText = Convert.ToString(key.GetValue("CurrentBuild"), System.Globalization.CultureInfo.InvariantCulture);
        var build = int.TryParse(buildText, out var parsed) ? parsed : (int?)null;
        var revision = key.GetValue("UBR") is int ubr ? ubr : (int?)null;
        var display = key.GetValue("DisplayVersion") as string ?? key.GetValue("ReleaseId") as string;

        DateTimeOffset? installed = key.GetValue("InstallDate") is int seconds && seconds > 0
            ? DateTimeOffset.FromUnixTimeSeconds(seconds).ToLocalTime()
            : null;

        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        return new WindowsInfo(
            WindowsNames.ProductName(key.GetValue("ProductName") as string, build),
            display,
            WindowsNames.BuildText(buildText, revision),
            RuntimeInformation.OSArchitecture.ToString(),
            installed,
            DateTimeOffset.Now - uptime);
    }
}
