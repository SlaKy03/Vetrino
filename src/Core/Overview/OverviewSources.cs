using Vetrino.Core.Overview.Windows;

namespace Vetrino.Core.Overview;

/// <summary>Creates the source for the running system.</summary>
public static class OverviewSources
{
    /// <exception cref="PlatformNotSupportedException">The PC is not running Windows.</exception>
    public static IOverviewSource CreateDefault() =>
        OperatingSystem.IsWindows()
            ? new WindowsOverviewSource()
            : throw new PlatformNotSupportedException("The PC overview works only on Windows.");
}
