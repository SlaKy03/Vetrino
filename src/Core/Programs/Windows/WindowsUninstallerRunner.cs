using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Vetrino.Core.Programs.Windows;

/// <summary>
/// Starts an uninstaller with its own window, through the shell so that Windows can ask for administrator
/// rights when it needs them, and waits until it has ended. Many uninstallers copy themselves to a
/// temporary folder, start the copy and exit at once: the process is put in a job object, and the wait
/// goes on while a process of the job runs and the program is still installed (see <see cref="UninstallWait"/>).
/// The job never ends them: closing Vetrino does not stop an uninstall.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsUninstallerRunner : IUninstallerRunner
{
    private const int JobObjectBasicAccountingInformation = 1;

    public int Run(string programPath, string arguments) => Start(programPath, arguments, null);

    public int Run(string programPath, string arguments, Func<bool> isGone)
    {
        ArgumentNullException.ThrowIfNull(isGone);
        return Start(programPath, arguments, isGone);
    }

    private static int Start(string programPath, string arguments, Func<bool>? isGone)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(programPath);

        var info = new ProcessStartInfo(programPath, arguments ?? string.Empty)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(programPath) ?? string.Empty,
        };

        using var job = CreateJobObject(IntPtr.Zero, null);
        using var process = Process.Start(info) ?? throw new InvalidOperationException(programPath);

        // Assignment can fail, for example when Windows started the uninstaller elevated: then only the
        // uninstaller itself is waited for.
        var tracked = !job.IsInvalid && AssignProcessToJobObject(job, process.Handle);

        process.WaitForExit();
        UninstallWait.Run(tracked ? () => ActiveProcesses(job) : null, isGone, Thread.Sleep);
        return process.ExitCode;
    }

    private static uint ActiveProcesses(SafeFileHandle job)
    {
        return QueryInformationJobObject(job, JobObjectBasicAccountingInformation, out var info, (uint)Marshal.SizeOf<BasicAccounting>(), IntPtr.Zero)
            ? info.ActiveProcesses
            : 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicAccounting
    {
        public long TotalUserTime;
        public long TotalKernelTime;
        public long ThisPeriodTotalUserTime;
        public long ThisPeriodTotalKernelTime;
        public uint TotalPageFaultCount;
        public uint TotalProcesses;
        public uint ActiveProcesses;
        public uint TotalTerminatedProcesses;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateJobObject(IntPtr attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle job, IntPtr process);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryInformationJobObject(SafeFileHandle job, int infoClass, out BasicAccounting info, uint length, IntPtr returnLength);
}
