using Vetrino.Core.Localization;

namespace Vetrino.Core.Repairs.Services;

/// <summary>Where a Windows service is in its life: stopped, running, or on its way between the two.</summary>
public enum ServiceState
{
    Stopped,
    Running,

    /// <summary>Starting, stopping, pausing or paused.</summary>
    Changing,
}

/// <summary>The state of a service and whether it is allowed to start.</summary>
public sealed record ServiceStatus(ServiceState State, bool IsDisabled);

/// <summary>
/// Stops and starts Windows services through the service manager, without starting any other
/// program. Windows and the tests each have their own implementation.
/// </summary>
public interface IServiceControl
{
    /// <summary>The current status, or null when the service does not exist.</summary>
    ServiceStatus? GetStatus(string name);

    /// <summary>
    /// Stops the service, and before it the services that depend on it, and waits until it has stopped.
    /// Throws <see cref="TimeoutException"/> when it takes longer than <paramref name="timeout"/>
    /// and <see cref="InvalidOperationException"/> when Windows refuses.
    /// </summary>
    void Stop(string name, TimeSpan timeout);

    /// <summary>
    /// Starts the service and waits until it runs. Throws like <see cref="Stop"/>.
    /// </summary>
    void Start(string name, TimeSpan timeout);

    /// <summary>
    /// The services that are running now and would be stopped together with this one, because they depend on it
    /// directly or through another service. A service always comes after the ones it depends on, so they can be
    /// started again in this order. Empty when the service is missing or cannot be read.
    /// </summary>
    IReadOnlyList<string> RunningDependents(string name) => [];
}

/// <summary>Used where there are no Windows services (not Windows): it never changes anything.</summary>
public sealed class UnavailableServiceControl : IServiceControl
{
    public ServiceStatus? GetStatus(string name) => null;

    public void Stop(string name, TimeSpan timeout) =>
        throw new InvalidOperationException(Text.Get(TextKeys.SafetyReasonNotWindows));

    public void Start(string name, TimeSpan timeout) =>
        throw new InvalidOperationException(Text.Get(TextKeys.SafetyReasonNotWindows));
}
