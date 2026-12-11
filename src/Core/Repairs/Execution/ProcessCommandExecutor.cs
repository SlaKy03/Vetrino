using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Vetrino.Core.Repairs.Execution;

/// <summary>
/// Runs a program without a window, reads its output as it is written and waits for it to end.
/// The program gets no input, so nothing can wait for a key.
/// </summary>
public sealed class ProcessCommandExecutor : ICommandExecutor
{
    private const int ReadBufferSize = 4096;
    private const int MaxLines = 2000;

    private static readonly TimeSpan PipeWait = TimeSpan.FromSeconds(10);

    public CommandResult Run(string programPath, string arguments, Action<string>? onLine) =>
        Run(programPath, arguments, onLine, Timeout.InfiniteTimeSpan, CancellationToken.None);

    public CommandResult Run(string programPath, string arguments, Action<string>? onLine, TimeSpan limit, CancellationToken stop)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(programPath);
        ArgumentNullException.ThrowIfNull(arguments);

        var info = new ProcessStartInfo(programPath, arguments)
        {
            // The tools live in System32: running them there keeps a Downloads or USB folder that Vetrino
            // was started from out of their search for files and libraries.
            WorkingDirectory = Path.GetDirectoryName(programPath) ?? string.Empty,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        using var process = Process.Start(info) ?? throw new InvalidOperationException(programPath);
        process.StandardInput.Close();

        var gate = new Lock();
        var lines = new List<string>();
        void Collect(string line)
        {
            lock (gate)
            {
                OutputText.Add(lines, line);
                if (lines.Count > MaxLines)
                {
                    lines.RemoveAt(0);
                }

                onLine?.Invoke(line);
            }
        }

        var oem = OemEncoding();
        var readers = new[]
        {
            Task.Run(() => Pump(process.StandardOutput.BaseStream, oem, Collect)),
            Task.Run(() => Pump(process.StandardError.BaseStream, oem, Collect)),
        };

        var ended = WaitFor(process, limit, stop);
        // A helper process that outlives the tool may keep the pipes open: do not wait for it forever.
        Task.WaitAll(readers, PipeWait);

        lock (gate)
        {
            var output = string.Join('\n', lines);
            return ended switch
            {
                Ending.Finished => new CommandResult(process.ExitCode, output),
                _ => throw new CommandStoppedException(ended == Ending.TimedOut, output),
            };
        }
    }

    private enum Ending
    {
        Finished,
        Stopped,
        TimedOut,
    }

    private static Ending WaitFor(Process process, TimeSpan limit, CancellationToken stop)
    {
        using var timer = new CancellationTokenSource();
        if (limit > TimeSpan.Zero)
        {
            timer.CancelAfter(limit);
        }

        using var either = CancellationTokenSource.CreateLinkedTokenSource(stop, timer.Token);
        try
        {
            process.WaitForExitAsync(either.Token).GetAwaiter().GetResult();
            return Ending.Finished;
        }
        catch (OperationCanceledException)
        {
            End(process);
            return stop.IsCancellationRequested ? Ending.Stopped : Ending.TimedOut;
        }
    }

    // The tool and whatever it started are ended together, so nothing keeps working with nobody watching it.
    private static void End(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(PipeWait);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException or AggregateException)
        {
            // It ended on its own in the meantime, or Windows refuses: there is nothing more to end.
        }
    }

    private static void Pump(Stream stream, Encoding fallback, Action<string> emit)
    {
        var decoder = new OutputDecoder(fallback);
        var splitter = new LineSplitter(emit);
        var buffer = new byte[ReadBufferSize];

        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            splitter.Feed(decoder.Decode(buffer.AsSpan(0, read)));
        }

        splitter.Finish();
    }

    // Console tools write in the OEM code page of the system, not in the ANSI one.
    private static Encoding OemEncoding()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var codePage = OperatingSystem.IsWindows() ? (int)GetOEMCP() : CultureInfo.CurrentCulture.TextInfo.OEMCodePage;
            return Encoding.GetEncoding(codePage);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return Encoding.UTF8;
        }
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint GetOEMCP();
}
