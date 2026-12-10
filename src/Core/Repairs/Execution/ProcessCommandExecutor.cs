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

    public CommandResult Run(string programPath, string arguments, Action<string>? onLine)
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

        process.WaitForExit();
        // A helper process that outlives the tool may keep the pipes open: do not wait for it forever.
        Task.WaitAll(readers, TimeSpan.FromSeconds(10));

        lock (gate)
        {
            return new CommandResult(process.ExitCode, string.Join('\n', lines));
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
