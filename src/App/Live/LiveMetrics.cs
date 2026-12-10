using System.Runtime.InteropServices;

namespace Vetrino.App.Live;

/// <summary>One reading of the processor and the memory.</summary>
internal readonly record struct MetricSample(double CpuPercent, double MemoryPercent, long MemoryTotalBytes, long MemoryAvailableBytes);

/// <summary>
/// Reads the processor and memory load of the whole PC with two cheap Windows calls: no counters to set up,
/// nothing to install, nothing written. The processor figure is the change since the previous reading.
/// </summary>
internal sealed class LiveMetrics
{
    private long _lastIdle;
    private long _lastTotal;
    private bool _hasPrevious;

    public MetricSample Read()
    {
        var cpu = ReadCpu();

        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status))
        {
            return new MetricSample(cpu, 0, 0, 0);
        }

        var used = status.TotalPhysical - status.AvailablePhysical;
        var percent = status.TotalPhysical == 0 ? 0 : (double)used / status.TotalPhysical * 100;
        return new MetricSample(cpu, percent, (long)status.TotalPhysical, (long)status.AvailablePhysical);
    }

    private double ReadCpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
        {
            return 0;
        }

        // The kernel time already contains the idle time.
        var total = kernel + user;
        var result = 0.0;
        if (_hasPrevious && total > _lastTotal)
        {
            var totalDelta = total - _lastTotal;
            var idleDelta = idle - _lastIdle;
            result = Math.Clamp((double)(totalDelta - idleDelta) / totalDelta * 100, 0, 100);
        }

        _lastIdle = idle;
        _lastTotal = total;
        _hasPrevious = true;
        return result;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus buffer);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
}
