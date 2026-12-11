using System.Runtime.InteropServices;
using Vetrino.Core.Printers.Windows;

namespace Vetrino.Core.Tests.Printers;

public class SpoolerBufferTests
{
    // A fake spooler call: each answer says how much room it needs; a call with enough room succeeds.
    private static SpoolerBuffer.Call Spooler(Queue<uint> sizes, uint records, List<uint> offered)
    {
        return (IntPtr memory, uint size, out uint needed, out uint returned) =>
        {
            offered.Add(size);
            needed = sizes.Count > 1 ? sizes.Dequeue() : sizes.Peek();
            returned = 0;
            if (memory != IntPtr.Zero && size >= needed)
            {
                returned = records;
                return true;
            }

            Marshal.SetLastPInvokeError(SpoolerBuffer.ErrorInsufficientBuffer);
            return false;
        };
    }

    [Fact]
    public void Read_FillsTheRoomTheFirstCallAskedFor()
    {
        var offered = new List<uint>();

        var memory = SpoolerBuffer.Read(Spooler(new Queue<uint>([64u]), 2, offered), out var count);

        Assert.NotEqual(IntPtr.Zero, memory);
        Marshal.FreeHGlobal(memory);
        Assert.Equal(2, count);
        Assert.Equal([0u, 64u], offered);
    }

    [Fact]
    public void Read_TriesAgainWhenTheAnswerGrewBetweenTheTwoCalls()
    {
        var offered = new List<uint>();

        // A document arrives after the first call: the second one needs more room than it was given.
        var memory = SpoolerBuffer.Read(Spooler(new Queue<uint>([64u, 128u, 128u]), 3, offered), out var count);

        Assert.NotEqual(IntPtr.Zero, memory);
        Marshal.FreeHGlobal(memory);
        Assert.Equal(3, count);
        Assert.Equal([0u, 64u, 128u], offered);
    }

    [Fact]
    public void Read_GivesUpWhenTheAnswerKeepsGrowing()
    {
        var offered = new List<uint>();

        var memory = SpoolerBuffer.Read(Spooler(new Queue<uint>([64u, 128u, 256u, 512u, 1024u]), 1, offered), out var count);

        Assert.Equal(IntPtr.Zero, memory);
        Assert.Equal(-1, count);
        Assert.Equal(4, offered.Count);
    }

    [Fact]
    public void Read_NothingToListIsAnEmptyAnswer()
    {
        var memory = SpoolerBuffer.Read(
            (IntPtr _, uint _, out uint needed, out uint returned) =>
            {
                needed = 0;
                returned = 0;
                return true;
            },
            out var count);

        Assert.Equal(IntPtr.Zero, memory);
        Assert.Equal(0, count);
    }

    [Fact]
    public void Read_AnErrorOtherThanTooLittleRoomIsNoAnswer()
    {
        var memory = SpoolerBuffer.Read(
            (IntPtr _, uint _, out uint needed, out uint returned) =>
            {
                needed = 0;
                returned = 0;
                Marshal.SetLastPInvokeError(1722); // RPC server unavailable
                return false;
            },
            out var count);

        Assert.Equal(IntPtr.Zero, memory);
        Assert.Equal(-1, count);
    }
}
