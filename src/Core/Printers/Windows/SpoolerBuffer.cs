using System.Runtime.InteropServices;

namespace Vetrino.Core.Printers.Windows;

/// <summary>
/// The usual two calls of the spooler API: the first says how much room the answer needs, the second fills it.
/// The answer can grow between the two (a document arrives, a printer is added), so the pair is tried again a few times.
/// </summary>
internal static class SpoolerBuffer
{
    internal const int ErrorInsufficientBuffer = 122;
    private const int Attempts = 3;

    internal delegate bool Call(IntPtr memory, uint size, out uint needed, out uint returned);

    /// <summary>
    /// Returns the filled memory, which the caller frees. Returns zero with a count of zero when there is nothing,
    /// and zero with a count of -1 when Windows cannot answer.
    /// </summary>
    public static IntPtr Read(Call call, out int count)
    {
        count = -1;
        if (call(IntPtr.Zero, 0, out var needed, out _))
        {
            count = 0;
            return IntPtr.Zero;
        }

        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (Marshal.GetLastPInvokeError() != ErrorInsufficientBuffer || needed == 0)
            {
                return IntPtr.Zero;
            }

            var memory = Marshal.AllocHGlobal(checked((int)needed));
            if (call(memory, needed, out var more, out var returned))
            {
                count = (int)returned;
                return memory;
            }

            Marshal.FreeHGlobal(memory);
            needed = more;
        }

        return IntPtr.Zero;
    }
}
