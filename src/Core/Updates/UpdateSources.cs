using Vetrino.Core.Updates.Windows;

namespace Vetrino.Core.Updates;

/// <summary>Creates the update source for the running system.</summary>
public static class UpdateSources
{
    public static IUpdateSource CreateDefault() =>
        OperatingSystem.IsWindows() ? new WindowsUpdateSource() : new UnavailableUpdateSource();
}
