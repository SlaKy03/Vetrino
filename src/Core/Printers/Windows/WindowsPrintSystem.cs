using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Vetrino.Core.Printers.Windows;

/// <summary>
/// The printers and their queues through the spooler API of Windows (<c>winspool.drv</c>), without starting any
/// other program. The records Windows returns are read by offset, so a wrong guess about a layout cannot corrupt memory.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsPrintSystem : IPrintSystem
{
    private const uint EnumLocal = 0x2;
    private const uint EnumConnections = 0x4;
    private const int ErrorInsufficientBuffer = 122;
    private const uint PrinterAccessAdminister = 0x4;
    private const uint PrinterControlPurge = 3;

    private static readonly int P = IntPtr.Size;

    // PRINTER_INFO_2: 13 pointers, then 8 DWORDs (Attributes, Priority, DefaultPriority, StartTime, UntilTime, Status, cJobs, AveragePPM).
    private static int PrinterInfoSize => 13 * P + 32;

    private static int PrinterStatusOffset => 13 * P + 20;

    private static int PrinterJobCountOffset => 13 * P + 24;

    // JOB_INFO_1: JobId, six pointers (printer, machine, user, document, datatype, status), five DWORDs
    // (Status, Priority, Position, TotalPages, PagesPrinted) and a SYSTEMTIME of 16 bytes, padded to the pointer size.
    private static int JobInfoSize => (7 * P + 36 + P - 1) / P * P;

    private static int JobTotalPagesOffset => 7 * P + 12;

    public IReadOnlyList<PrinterInfo>? ListPrinters()
    {
        var buffer = Enumerate(
            (IntPtr memory, uint size, out uint needed, out uint returned) =>
                EnumPrintersW(EnumLocal | EnumConnections, null, 2, memory, size, out needed, out returned),
            out var count);
        if (buffer == IntPtr.Zero)
        {
            return count == 0 ? [] : null;
        }

        try
        {
            var defaultName = DefaultPrinterName();
            var printers = new List<PrinterInfo>(count);
            for (var i = 0; i < count; i++)
            {
                var record = buffer + (i * PrinterInfoSize);
                var name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(record, P)) ?? string.Empty;
                var port = Marshal.PtrToStringUni(Marshal.ReadIntPtr(record, 3 * P)) ?? string.Empty;
                var driver = Marshal.PtrToStringUni(Marshal.ReadIntPtr(record, 4 * P)) ?? string.Empty;
                var status = unchecked((uint)Marshal.ReadInt32(record, PrinterStatusOffset));
                var jobCount = Marshal.ReadInt32(record, PrinterJobCountOffset);
                if (name.Length == 0)
                {
                    continue;
                }

                printers.Add(new PrinterInfo(
                    name,
                    driver,
                    port,
                    string.Equals(name, defaultName, StringComparison.OrdinalIgnoreCase),
                    PrinterStates.FromFlags(status),
                    jobCount > 0 ? ReadJobs(name) : []));
            }

            return [.. printers.OrderByDescending(p => p.IsDefault).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public void PurgeQueue(string printerName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);

        var defaults = Marshal.AllocHGlobal(3 * P);
        try
        {
            // PRINTER_DEFAULTS: datatype, devmode, desired access. Only the access is set.
            Marshal.WriteIntPtr(defaults, 0, IntPtr.Zero);
            Marshal.WriteIntPtr(defaults, P, IntPtr.Zero);
            Marshal.WriteIntPtr(defaults, 2 * P, IntPtr.Zero);
            Marshal.WriteInt32(defaults, 2 * P, unchecked((int)PrinterAccessAdminister));

            if (!OpenPrinterW(printerName, out var handle, defaults))
            {
                throw new InvalidOperationException(new Win32Exception(Marshal.GetLastWin32Error()).Message);
            }

            try
            {
                if (!SetPrinterW(handle, 0, IntPtr.Zero, PrinterControlPurge))
                {
                    throw new InvalidOperationException(new Win32Exception(Marshal.GetLastWin32Error()).Message);
                }
            }
            finally
            {
                ClosePrinter(handle);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(defaults);
        }
    }

    private static List<PrintJobInfo> ReadJobs(string printerName)
    {
        var jobs = new List<PrintJobInfo>();
        if (!OpenPrinterW(printerName, out var handle, IntPtr.Zero))
        {
            return jobs;
        }

        try
        {
            var buffer = Enumerate(
                (IntPtr memory, uint size, out uint needed, out uint returned) =>
                    EnumJobsW(handle, 0, uint.MaxValue, 1, memory, size, out needed, out returned),
                out var count);
            if (buffer == IntPtr.Zero)
            {
                return jobs;
            }

            try
            {
                for (var i = 0; i < count; i++)
                {
                    var record = buffer + (i * JobInfoSize);
                    var id = Marshal.ReadInt32(record, 0);
                    var user = Marshal.PtrToStringUni(Marshal.ReadIntPtr(record, P + (2 * P))) ?? string.Empty;
                    var document = Marshal.PtrToStringUni(Marshal.ReadIntPtr(record, P + (3 * P))) ?? string.Empty;
                    var pages = Marshal.ReadInt32(record, JobTotalPagesOffset);
                    jobs.Add(new PrintJobInfo(id, document, user, pages));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        finally
        {
            ClosePrinter(handle);
        }

        return jobs;
    }

    private delegate bool EnumCall(IntPtr memory, uint size, out uint needed, out uint returned);

    // The usual two calls: the first says how much room the answer needs, the second fills it.
    // Returns zero (and a count of zero) when there is nothing, and zero with a count of -1 when Windows cannot answer.
    private static IntPtr Enumerate(EnumCall call, out int count)
    {
        count = -1;
        if (call(IntPtr.Zero, 0, out var needed, out var returned))
        {
            count = 0;
            return IntPtr.Zero;
        }

        if (Marshal.GetLastWin32Error() != ErrorInsufficientBuffer || needed == 0)
        {
            return IntPtr.Zero;
        }

        var memory = Marshal.AllocHGlobal((int)needed);
        if (!call(memory, needed, out _, out returned))
        {
            Marshal.FreeHGlobal(memory);
            return IntPtr.Zero;
        }

        count = (int)returned;
        return memory;
    }

    private static string? DefaultPrinterName()
    {
        var size = 0;
        GetDefaultPrinterW(null, ref size);
        if (size <= 1)
        {
            return null;
        }

        var name = new StringBuilder(size);
        return GetDefaultPrinterW(name, ref size) ? name.ToString() : null;
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool EnumPrintersW(uint flags, string? name, uint level, IntPtr printerEnum, uint size, out uint needed, out uint returned);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool EnumJobsW(IntPtr printer, uint firstJob, uint jobCount, uint level, IntPtr jobs, uint size, out uint needed, out uint returned);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool OpenPrinterW(string printerName, out IntPtr printer, IntPtr defaults);

    [DllImport("winspool.drv", ExactSpelling = true, SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr printer);

    [DllImport("winspool.drv", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetPrinterW(IntPtr printer, uint level, IntPtr info, uint command);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool GetDefaultPrinterW(StringBuilder? buffer, ref int size);
}
