using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Vetrino.Core.Cleanup.Windows;

/// <summary>
/// The Recycle Bin through the Windows shell (<c>SHQueryRecycleBin</c> and <c>SHEmptyRecycleBin</c>), so Windows
/// itself does the emptying: Vetrino never opens or deletes the <c>$Recycle.Bin</c> folders.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsRecycleBin : IRecycleBin
{
    private const uint NoConfirmation = 0x1;
    private const uint NoProgressUi = 0x2;
    private const uint NoSound = 0x4;

    public RecycleBinContent? Query()
    {
        var info = new ShQueryRbInfo { Size = Marshal.SizeOf<ShQueryRbInfo>() };
        return SHQueryRecycleBinW(null, ref info) == 0 ? new RecycleBinContent(info.Bytes, info.Items) : null;
    }

    public void Empty()
    {
        // Shell functions are written for the single-threaded apartment that Explorer and desktop programs use;
        // a worker thread of the thread pool is not one. The call gets a short-lived thread of its own.
        var result = 0;
        var thread = new Thread(() => result = SHEmptyRecycleBinW(IntPtr.Zero, null, NoConfirmation | NoProgressUi | NoSound))
        {
            IsBackground = true,
            Name = "Vetrino Recycle Bin",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        // An already empty bin is reported as E_UNEXPECTED on some versions of Windows: nothing was left to do.
        if (result != 0 && Query() is not { Items: 0 })
        {
            throw Marshal.GetExceptionForHR(result) ?? new IOException($"0x{result:X8}");
        }
    }

    // On 64-bit Windows the structure has its natural layout: 4 bytes, 4 of padding, then two 64-bit numbers.
    [StructLayout(LayoutKind.Sequential)]
    private struct ShQueryRbInfo
    {
        public int Size;
        public long Bytes;
        public long Items;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHQueryRecycleBinW(string? rootPath, ref ShQueryRbInfo info);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHEmptyRecycleBinW(IntPtr window, string? rootPath, uint flags);
}
