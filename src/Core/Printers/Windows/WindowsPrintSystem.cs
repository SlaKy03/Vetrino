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

    // PRINTER_INFO_4: printer name, server name, Attributes; padded to the pointer size.
    private static int NameInfoSize => (2 * P + 4 + P - 1) / P * P;

    // PRINTER_INFO_2: 13 pointers, then 8 DWORDs (Attributes, Priority, DefaultPriority, StartTime, UntilTime, Status, cJobs, AveragePPM).
    private static int PrinterStatusOffset => 13 * P + 20;

    private static int PrinterJobCountOffset => 13 * P + 24;

    // JOB_INFO_1: JobId, six pointers (printer, machine, user, document, datatype, status), five DWORDs
    // (Status, Priority, Position, TotalPages, PagesPrinted) and a SYSTEMTIME of 16 bytes, padded to the pointer size.
    private static int JobInfoSize => (7 * P + 36 + P - 1) / P * P;

    private static int JobTotalPagesOffset => 7 * P + 12;

    /// <summary>How long one printer may take to answer; a print server that is down can keep Windows waiting for minutes.</summary>
    internal static readonly TimeSpan PrinterLimit = TimeSpan.FromSeconds(5);

    public IReadOnlyList<PrinterInfo>? ListPrinters()
    {
        // Level 4 is answered from the PC's own list: unlike level 2 it never asks a print server.
        var buffer = SpoolerBuffer.Read(
            (IntPtr memory, uint size, out uint needed, out uint returned) =>
                EnumPrintersW(EnumLocal | EnumConnections, null, 4, memory, size, out needed, out returned),
            out var count);
        if (buffer == IntPtr.Zero)
        {
            return count == 0 ? [] : null;
        }

        var names = new List<string>(count);
        try
        {
            for (var i = 0; i < count; i++)
            {
                var name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(buffer + (i * NameInfoSize), 0)) ?? string.Empty;
                if (name.Length > 0)
                {
                    names.Add(name);
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        var defaultName = DefaultPrinterName();

        // Each printer is read on its own, all at once, so one server that does not answer delays nobody else.
        var reads = names.Select(name => Task.Run(() => ReadPrinter(name, defaultName))).ToArray();
        var printers = new List<PrinterInfo>(names.Count);
        for (var i = 0; i < names.Count; i++)
        {
            var read = reads[i];
            var printer = read.Wait(PrinterLimit) ? read.Result : null;
            printers.Add(printer ?? NotAnswering(names[i], defaultName));
        }

        return [.. printers.OrderByDescending(p => p.IsDefault).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    // The printer stays in the list, so it can still be recognized, with what is known without asking it.
    private static PrinterInfo NotAnswering(string name, string? defaultName) =>
        new(name, string.Empty, string.Empty, IsDefault(name, defaultName), PrinterState.NotResponding, []);

    private static bool IsDefault(string name, string? defaultName) =>
        string.Equals(name, defaultName, StringComparison.OrdinalIgnoreCase);

    // Null when the printer cannot be opened or read: it is shown as not answering.
    private static PrinterInfo? ReadPrinter(string name, string? defaultName)
    {
        if (!OpenPrinterW(name, out var handle, IntPtr.Zero))
        {
            return null;
        }

        try
        {
            var record = SpoolerBuffer.Read(
                (IntPtr memory, uint size, out uint needed, out uint returned) =>
                {
                    returned = 1;
                    return GetPrinterW(handle, 2, memory, size, out needed);
                },
                out var count);
            if (record == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var port = Marshal.PtrToStringUni(Marshal.ReadIntPtr(record, 3 * P)) ?? string.Empty;
                var driver = Marshal.PtrToStringUni(Marshal.ReadIntPtr(record, 4 * P)) ?? string.Empty;
                var status = unchecked((uint)Marshal.ReadInt32(record, PrinterStatusOffset));
                var jobCount = Marshal.ReadInt32(record, PrinterJobCountOffset);
                return new PrinterInfo(
                    name,
                    driver,
                    port,
                    IsDefault(name, defaultName),
                    PrinterStates.FromFlags(status),
                    jobCount > 0 ? ReadJobs(handle) : []);
            }
            finally
            {
                Marshal.FreeHGlobal(record);
            }
        }
        finally
        {
            ClosePrinter(handle);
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

    private static List<PrintJobInfo> ReadJobs(IntPtr handle)
    {
        var jobs = new List<PrintJobInfo>();
        var buffer = SpoolerBuffer.Read(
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

        return jobs;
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

    [DllImport("winspool.drv", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetPrinterW(IntPtr printer, uint level, IntPtr info, uint size, out uint needed);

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
