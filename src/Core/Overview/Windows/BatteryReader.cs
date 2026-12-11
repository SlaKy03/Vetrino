using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Vetrino.Core.Overview.Windows;

/// <summary>
/// Reads the batteries from the Windows battery driver, the same way the system's own power settings do:
/// it opens each battery device (with the access level Microsoft's battery sample uses, because the driver wants it) and only asks it for its capacity, charge and cycle count.
/// Nothing is written, no command is run and no setting is changed. A PC without a battery gives an empty list.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class BatteryReader
{
    private static readonly Guid BatteryClass = new("72631e54-78a4-11d0-bcf7-00aa00b7b32a");

    private const uint DigcfPresent = 0x2;
    private const uint DigcfDeviceInterface = 0x10;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 1;
    private const uint FileShareWrite = 2;
    private const uint OpenExisting = 3;
    private const int ErrorNoMoreItems = 259;
    private const int ErrorInsufficientBuffer = 122;

    private const uint IoctlQueryTag = 0x294040;
    private const uint IoctlQueryInformation = 0x294044;
    private const uint IoctlQueryStatus = 0x29404C;

    private const int LevelInformation = 0;
    private const int LevelDeviceName = 4;
    private const int LevelManufactureName = 6;

    private const uint CapabilitySystemBattery = 0x80000000;
    private const uint CapabilityRelative = 0x40000000;
    private const uint UnknownCapacity = 0xFFFFFFFF;

    private const uint PowerOnLine = 0x1;
    private const uint PowerDischarging = 0x2;
    private const uint PowerCharging = 0x4;

    public static BatteryInfo Read()
    {
        var batteries = new List<BatteryUnit>();
        var devices = SetupDiGetClassDevs(in BatteryClass, null, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
        if (devices.IsInvalid)
        {
            devices.Dispose();
            return new BatteryInfo(batteries);
        }

        using (devices)
        {
            for (uint index = 0; ; index++)
            {
                var data = new DeviceInterfaceData { Size = (uint)Marshal.SizeOf<DeviceInterfaceData>() };
                if (!SetupDiEnumDeviceInterfaces(devices, IntPtr.Zero, in BatteryClass, index, ref data))
                {
                    if (Marshal.GetLastWin32Error() == ErrorNoMoreItems)
                    {
                        break;
                    }

                    throw new Win32Exception();
                }

                var path = DevicePath(devices, ref data);
                if (path is not null && ReadUnit(path) is { } unit)
                {
                    batteries.Add(unit);
                }
            }
        }

        return new BatteryInfo(batteries);
    }

    private static string? DevicePath(SafeHandle devices, ref DeviceInterfaceData data)
    {
        SetupDiGetDeviceInterfaceDetail(devices, ref data, IntPtr.Zero, 0, out var needed, IntPtr.Zero);
        if (Marshal.GetLastWin32Error() != ErrorInsufficientBuffer || needed < 8)
        {
            return null;
        }

        var buffer = Marshal.AllocHGlobal((int)needed);
        try
        {
            // The first field is the size of the fixed part of the structure: 8 on 64-bit Windows, 6 on 32-bit.
            Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
            return SetupDiGetDeviceInterfaceDetail(devices, ref data, buffer, needed, out _, IntPtr.Zero)
                ? Marshal.PtrToStringUni(buffer + 4)
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static BatteryUnit? ReadUnit(string path)
    {
        using var file = CreateFile(path, GenericRead | GenericWrite, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (file.IsInvalid)
        {
            return null;
        }

        var wait = new byte[4];
        var tagBuffer = new byte[4];
        if (!DeviceIoControl(file, IoctlQueryTag, wait, 4, tagBuffer, 4, out _, IntPtr.Zero))
        {
            return null;
        }

        var tag = BinaryPrimitives.ReadUInt32LittleEndian(tagBuffer);
        if (tag == 0)
        {
            return null;
        }

        var info = Query(file, tag, LevelInformation, 64);
        if (info is null || info.Length < 36)
        {
            return null;
        }

        var capabilities = BinaryPrimitives.ReadUInt32LittleEndian(info);

        // Only the battery that powers the PC counts; a battery of a connected device (for example a UPS) does not.
        if ((capabilities & CapabilitySystemBattery) == 0)
        {
            return null;
        }

        var chemistry = Encoding.ASCII.GetString(info, 8, 4).Trim('\0', ' ');
        var absolute = (capabilities & CapabilityRelative) == 0;
        var design = absolute ? Capacity(BinaryPrimitives.ReadUInt32LittleEndian(info.AsSpan(12))) : null;
        var full = absolute ? Capacity(BinaryPrimitives.ReadUInt32LittleEndian(info.AsSpan(16))) : null;
        var cycles = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(info.AsSpan(32)), int.MaxValue);

        var (current, state) = Status(file, tag, absolute);

        return new BatteryUnit(
            Text(Query(file, tag, LevelDeviceName, 256)),
            Text(Query(file, tag, LevelManufactureName, 256)),
            string.IsNullOrEmpty(chemistry) ? null : chemistry,
            design,
            full,
            current,
            cycles > 0 ? cycles : null,
            state);
    }

    private static long? Capacity(uint value) => value == UnknownCapacity || value == 0 ? null : value;

    private static (long? Current, BatteryState State) Status(SafeFileHandle file, uint tag, bool absolute)
    {
        // BATTERY_WAIT_STATUS: tag, timeout 0 (answer at once), power state, low and high capacity (unused without a wait).
        var wait = new byte[20];
        BinaryPrimitives.WriteUInt32LittleEndian(wait, tag);
        var status = new byte[16];
        if (!DeviceIoControl(file, IoctlQueryStatus, wait, (uint)wait.Length, status, (uint)status.Length, out var returned, IntPtr.Zero)
            || returned < 16)
        {
            return (null, BatteryState.Unknown);
        }

        var power = BinaryPrimitives.ReadUInt32LittleEndian(status);
        var capacity = BinaryPrimitives.ReadUInt32LittleEndian(status.AsSpan(4));
        var state = (power & PowerCharging) != 0
            ? BatteryState.Charging
            : (power & PowerDischarging) != 0
                ? BatteryState.Discharging
                : (power & PowerOnLine) != 0 ? BatteryState.NotCharging : BatteryState.Unknown;
        return (absolute ? Capacity(capacity) : null, state);
    }

    private static byte[]? Query(SafeFileHandle file, uint tag, int level, int outputSize)
    {
        // BATTERY_QUERY_INFORMATION: tag, information level, at-rate (unused).
        var input = new byte[12];
        BinaryPrimitives.WriteUInt32LittleEndian(input, tag);
        BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(4), level);
        var output = new byte[outputSize];
        if (!DeviceIoControl(file, IoctlQueryInformation, input, (uint)input.Length, output, (uint)output.Length, out var returned, IntPtr.Zero))
        {
            return null;
        }

        return output.AsSpan(0, (int)Math.Min(returned, (uint)output.Length)).ToArray();
    }

    private static string? Text(byte[]? bytes)
    {
        if (bytes is null || bytes.Length < 2)
        {
            return null;
        }

        var text = Encoding.Unicode.GetString(bytes).Trim('\0', ' ');
        return text.Length == 0 ? null : text;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInterfaceData
    {
        public uint Size;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern SafeDeviceInfoSetHandle SetupDiGetClassDevs(in Guid classGuid, string? enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInterfaces(SafeHandle deviceInfoSet, IntPtr deviceInfoData, in Guid interfaceClassGuid, uint memberIndex, ref DeviceInterfaceData deviceInterfaceData);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(SafeHandle deviceInfoSet, ref DeviceInterfaceData deviceInterfaceData, IntPtr detailData, uint detailDataSize, out uint requiredSize, IntPtr deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFile(string fileName, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, uint inputSize, byte[] output, uint outputSize, out uint returned, IntPtr overlapped);

    private sealed class SafeDeviceInfoSetHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public SafeDeviceInfoSetHandle()
            : base(true)
        {
        }

        protected override bool ReleaseHandle() => SetupDiDestroyDeviceInfoList(handle);
    }
}
