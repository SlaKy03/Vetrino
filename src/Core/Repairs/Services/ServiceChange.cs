using System.ComponentModel;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Repairs.Services;

/// <summary>
/// Stops or starts one Windows service through the service manager. Unlike <c>net stop</c>, whose exit
/// code is the same for "not running" and for "access denied", it tells a service that was already in the
/// wanted state apart from one that Windows refused to change. A disabled service is never started: it may
/// have been turned off on purpose, so it is reported instead.
/// </summary>
public sealed class ServiceChange : IRestoreStep
{
    /// <summary>A service that is installing updates can take a while to stop.</summary>
    internal static readonly TimeSpan StopTimeout = TimeSpan.FromMinutes(2);

    internal static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(1);

    private readonly bool _start;
    private readonly IServiceControl _services;
    private readonly RepairEnvironment _environment;

    private ServiceChange(string name, bool start, IServiceControl services, RepairEnvironment environment)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Target = name;
        _start = start;
        _services = services;
        _environment = environment;
    }

    public ChangeKind Kind => _start ? ChangeKind.StartService : ChangeKind.StopService;

    /// <summary>Starting a service is what puts the PC back after a plan stopped it.</summary>
    public bool PutsBack => _start;

    /// <summary>The service name, for example <c>wuauserv</c>.</summary>
    public string Target { get; }

    internal static ServiceChange Stop(string name, IServiceControl services, RepairEnvironment environment) =>
        new(name, start: false, services, environment);

    internal static ServiceChange Start(string name, IServiceControl services, RepairEnvironment environment) =>
        new(name, start: true, services, environment);

    /// <summary>
    /// Start steps for the services that run now and that Windows stops together with the given ones. Stopping a
    /// service stops what depends on it, and starting it again does not bring those back: a print accounting
    /// service that depends on the spooler would stay off until the next restart of the PC. Read when the plan is
    /// made, before anything is stopped.
    /// </summary>
    internal static IReadOnlyList<ServiceChange> StartDependents(IEnumerable<string> stopped, IServiceControl services, RepairEnvironment environment)
    {
        var own = stopped.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = new List<string>();
        foreach (var name in own)
        {
            foreach (var dependent in SafeDependents(services, name))
            {
                if (!own.Contains(dependent) && !names.Contains(dependent, StringComparer.OrdinalIgnoreCase))
                {
                    names.Add(dependent);
                }
            }
        }

        return [.. names.Select(n => Start(n, services, environment))];
    }

    private static IReadOnlyList<string> SafeDependents(IServiceControl services, string name)
    {
        try
        {
            return services.RunningDependents(name);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or PlatformNotSupportedException)
        {
            return [];
        }
    }

    public ChangeCheck Check()
    {
        if (!_environment.IsWindows)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNotWindows));
        }

        if (!_environment.IsAdministrator)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNeedsAdmin));
        }

        var status = _services.GetStatus(Target);
        if (status is null)
        {
            return ChangeCheck.NotFound(Text.Format(TextKeys.RepairServiceMissing, Target));
        }

        return _start && status.IsDisabled && status.State != ServiceState.Running
            ? ChangeCheck.Blocked(Text.Format(TextKeys.RepairServiceDisabled, Target))
            : ChangeCheck.Ready;
    }

    public string? Apply()
    {
        var wanted = _start ? ServiceState.Running : ServiceState.Stopped;
        if (_services.GetStatus(Target) is { } status && status.State == wanted)
        {
            return Text.Get(_start ? TextKeys.RepairServiceAlreadyRunning : TextKeys.RepairServiceAlreadyStopped);
        }

        var timeout = _start ? StartTimeout : StopTimeout;
        try
        {
            if (_start)
            {
                _services.Start(Target, timeout);
            }
            else
            {
                _services.Stop(Target, timeout);
            }
        }
        catch (TimeoutException ex)
        {
            var key = _start ? TextKeys.RepairServiceStartTimeout : TextKeys.RepairServiceStopTimeout;
            throw new InvalidOperationException(Text.Format(key, Target, (int)timeout.TotalSeconds), ex);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // The service manager puts the reason (for example "Access is denied") in the inner exception.
            var reason = ex.InnerException is Win32Exception inner ? inner.Message : ex.Message;
            throw new InvalidOperationException(Text.Format(TextKeys.RepairServiceRefused, Target, reason), ex);
        }

        return Text.Get(_start ? TextKeys.RepairServiceStarted : TextKeys.RepairServiceStopped);
    }
}
