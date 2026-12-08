namespace Vetrino.Core.Overview;

public sealed record ComputerInfo(
    string Name,
    string UserName,
    bool IsAdministrator,
    string? Manufacturer,
    string? Model,
    string? SerialNumber,
    string? Domain);

public sealed record WindowsInfo(
    string ProductName,
    string? DisplayVersion,
    string Build,
    string Architecture,
    DateTimeOffset? InstalledOn,
    DateTimeOffset LastBoot);

public sealed record ProcessorInfo(string Name, int Cores, int LogicalProcessors, int? MaxMegahertz);

public sealed record GraphicsInfo(string Name, string? DriverVersion);

public sealed record HardwareInfo(
    IReadOnlyList<ProcessorInfo> Processors,
    string? BiosVersion,
    DateTimeOffset? BiosDate,
    string? BoardManufacturer,
    string? BoardModel,
    IReadOnlyList<GraphicsInfo> Graphics);

public sealed record MemoryModule(string? Slot, long CapacityBytes, int? SpeedMegahertz, string? Manufacturer);

public sealed record MemoryInfo(long TotalBytes, long AvailableBytes, IReadOnlyList<MemoryModule> Modules);

public enum DiskHealth
{
    Healthy,
    Warning,
    Unhealthy,
    Unknown,
}

/// <param name="MediaType">For example "SSD" or "HDD", when known.</param>
/// <param name="BusType">For example "NVMe", "SATA" or "USB", when known.</param>
public sealed record PhysicalDisk(int Number, string Model, long SizeBytes, string? MediaType, string? BusType, DiskHealth Health);

public sealed record Volume(string Root, string? Label, string FileSystem, long TotalBytes, long FreeBytes);

public sealed record DiskInfo(IReadOnlyList<PhysicalDisk> Physical, IReadOnlyList<Volume> Volumes);

public enum StartupScope
{
    Machine,
    User,
}

/// <param name="Location">Where it was found, such as a registry key or a folder.</param>
public sealed record StartupItem(string Name, string Command, string Location, StartupScope Scope, bool IsEnabled);

public enum SecurityCheckKind
{
    Antivirus,
    Firewall,
    UserAccountControl,
    SecureBoot,
    Tpm,
    BitLocker,
}

public enum SecurityStatus
{
    Ok,
    Warning,
    Unknown,
}

/// <param name="Detail">Neutral facts, such as product names or the TPM version.</param>
public sealed record SecurityCheck(SecurityCheckKind Kind, SecurityStatus Status, string? Detail);
