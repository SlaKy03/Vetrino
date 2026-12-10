using System.Runtime.Versioning;

namespace Vetrino.Core.Overview.Windows;

/// <summary>Reads the hardware, memory and disk sections.</summary>
[SupportedOSPlatform("windows")]
internal static class HardwareReader
{
    private const string StorageScope = @"root\Microsoft\Windows\Storage";

    public static HardwareInfo ReadHardware()
    {
        var processors = Wmi.Query("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor")
            .Select(r => new ProcessorInfo(
                r.GetString("Name") ?? "?",
                r.GetInt("NumberOfCores") ?? 0,
                r.GetInt("NumberOfLogicalProcessors") ?? 0,
                r.GetInt("MaxClockSpeed")))
            .ToList();

        var bios = Wmi.TryQuery("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS").FirstOrDefault();
        var board = Wmi.TryQuery("SELECT Manufacturer, Product FROM Win32_BaseBoard").FirstOrDefault();
        var graphics = Wmi.TryQuery("SELECT Name, DriverVersion FROM Win32_VideoController")
            .Select(r => new GraphicsInfo(r.GetString("Name") ?? "?", r.GetString("DriverVersion")))
            .ToList();

        return new HardwareInfo(
            processors,
            bios?.GetString("SMBIOSBIOSVersion"),
            CimDate.TryParse(bios?.GetString("ReleaseDate")),
            board?.GetString("Manufacturer"),
            board?.GetString("Product"),
            graphics);
    }

    public static MemoryInfo ReadMemory()
    {
        var os = Wmi.Query("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem").FirstOrDefault()
            ?? throw new InvalidOperationException("Windows did not report its memory.");

        var modules = Wmi.TryQuery("SELECT DeviceLocator, Capacity, Speed, Manufacturer FROM Win32_PhysicalMemory")
            .Select(r => new MemoryModule(
                r.GetString("DeviceLocator"),
                r.GetLong("Capacity") ?? 0,
                r.GetInt("Speed"),
                r.GetString("Manufacturer")))
            .ToList();

        // Windows reports these two values in kilobytes.
        return new MemoryInfo(
            (os.GetLong("TotalVisibleMemorySize") ?? 0) * 1024,
            (os.GetLong("FreePhysicalMemory") ?? 0) * 1024,
            modules);
    }

    public static DiskInfo ReadDisks()
    {
        var physical = ReadPhysicalDisks();
        var volumes = new List<Volume>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            // A drive that goes away or cannot be read while it is listed is left out, not the whole list.
            try
            {
                if (drive.DriveType == DriveType.Fixed && drive.IsReady)
                {
                    volumes.Add(new Volume(drive.Name, SafeLabel(drive), drive.DriveFormat, drive.TotalSize, drive.AvailableFreeSpace));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        return new DiskInfo(physical, volumes);
    }

    private static List<PhysicalDisk> ReadPhysicalDisks()
    {
        var storage = Wmi.TryQuery("SELECT DeviceId, FriendlyName, Size, MediaType, BusType, HealthStatus FROM MSFT_PhysicalDisk", StorageScope);
        if (storage.Count > 0)
        {
            return
            [
                .. storage.Select(r => new PhysicalDisk(
                    r.GetInt("DeviceId") ?? 0,
                    r.GetString("FriendlyName") ?? "?",
                    r.GetLong("Size") ?? 0,
                    MediaName(r.GetInt("MediaType")),
                    BusName(r.GetInt("BusType")),
                    HealthOf(r.GetInt("HealthStatus")))),
            ];
        }

        // Older systems: Win32_DiskDrive has no media type or real health.
        return
        [
            .. Wmi.TryQuery("SELECT Index, Model, Size, Status FROM Win32_DiskDrive")
                .Select(r => new PhysicalDisk(
                    r.GetInt("Index") ?? 0,
                    r.GetString("Model") ?? "?",
                    r.GetLong("Size") ?? 0,
                    null,
                    null,
                    string.Equals(r.GetString("Status"), "OK", StringComparison.OrdinalIgnoreCase) ? DiskHealth.Healthy : DiskHealth.Unknown)),
        ];
    }

    internal static string? MediaName(int? code) => code switch
    {
        3 => "HDD",
        4 => "SSD",
        5 => "SCM",
        _ => null,
    };

    internal static string? BusName(int? code) => code switch
    {
        3 => "ATA",
        7 => "USB",
        8 => "RAID",
        10 => "SAS",
        11 => "SATA",
        17 => "NVMe",
        _ => null,
    };

    internal static DiskHealth HealthOf(int? code) => code switch
    {
        0 => DiskHealth.Healthy,
        1 => DiskHealth.Warning,
        2 => DiskHealth.Unhealthy,
        _ => DiskHealth.Unknown,
    };

    private static string? SafeLabel(DriveInfo drive)
    {
        try
        {
            return drive.VolumeLabel;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
