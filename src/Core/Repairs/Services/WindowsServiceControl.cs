using System.ComponentModel;
using System.Runtime.Versioning;
using System.ServiceProcess;

namespace Vetrino.Core.Repairs.Services;

/// <summary>Talks to the Windows service manager through <see cref="ServiceController"/>.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsServiceControl : IServiceControl
{
    public ServiceStatus? GetStatus(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        // Listing the services tells a missing service apart from one that cannot be read.
        var services = ServiceController.GetServices();
        try
        {
            var service = services.FirstOrDefault(s => string.Equals(s.ServiceName, name, StringComparison.OrdinalIgnoreCase));
            return service is null
                ? null
                : new ServiceStatus(StateOf(service.Status), service.StartType == ServiceStartMode.Disabled);
        }
        finally
        {
            foreach (var service in services)
            {
                service.Dispose();
            }
        }
    }

    public void Stop(string name, TimeSpan timeout) => Control(name, service =>
    {
        if (service.Status == ServiceControllerStatus.Stopped)
        {
            return;
        }

        if (service.Status != ServiceControllerStatus.StopPending)
        {
            service.Stop(stopDependentServices: true);
        }

        service.WaitForStatus(ServiceControllerStatus.Stopped, timeout);
    });

    public void Start(string name, TimeSpan timeout) => Control(name, service =>
    {
        if (service.Status == ServiceControllerStatus.Running)
        {
            return;
        }

        // A service that is still stopping cannot be started yet.
        if (service.Status == ServiceControllerStatus.StopPending)
        {
            service.WaitForStatus(ServiceControllerStatus.Stopped, timeout);
        }

        if (service.Status != ServiceControllerStatus.StartPending)
        {
            service.Start();
        }

        service.WaitForStatus(ServiceControllerStatus.Running, timeout);
    });

    private static void Control(string name, Action<ServiceController> action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        using var service = new ServiceController(name);
        try
        {
            action(service);
        }
        catch (System.ServiceProcess.TimeoutException ex)
        {
            throw new System.TimeoutException(ex.Message, ex);
        }
        catch (Win32Exception ex)
        {
            throw new InvalidOperationException(ex.Message, ex);
        }
    }

    private static ServiceState StateOf(ServiceControllerStatus status) => status switch
    {
        ServiceControllerStatus.Stopped => ServiceState.Stopped,
        ServiceControllerStatus.Running => ServiceState.Running,
        _ => ServiceState.Changing,
    };
}
