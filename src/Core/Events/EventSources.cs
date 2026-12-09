using Vetrino.Core.Events.Windows;

namespace Vetrino.Core.Events;

/// <summary>Creates the event source for the running system.</summary>
public static class EventSources
{
    /// <exception cref="PlatformNotSupportedException">The PC is not running Windows.</exception>
    public static IEventSource CreateDefault() =>
        OperatingSystem.IsWindows()
            ? new WindowsEventSource()
            : throw new PlatformNotSupportedException("The event log diagnosis works only on Windows.");
}
