namespace Vetrino.Core.Repairs;

/// <summary>The basic repairs Vetrino offers.</summary>
public enum RepairId
{
    /// <summary>Create a System Restore point, to go back if a repair goes wrong.</summary>
    RestorePoint,

    /// <summary>System File Checker: <c>sfc /scannow</c>.</summary>
    SystemFiles,

    /// <summary>DISM: check and restore the component store.</summary>
    ComponentStore,

    /// <summary>Stop the update services, rename the update folders, start the services.</summary>
    WindowsUpdate,

    /// <summary>Clear the DNS resolver cache.</summary>
    DnsCache,

    /// <summary>DNS cache, Winsock and TCP/IP reset.</summary>
    Network,

    /// <summary>Remove old temporary files through safe deletion.</summary>
    TempFiles,
}
