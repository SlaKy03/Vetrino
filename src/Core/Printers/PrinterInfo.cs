namespace Vetrino.Core.Printers;

/// <summary>What a printer is doing, boiled down from the many status flags Windows has.</summary>
public enum PrinterState
{
    Ready,
    Printing,
    Paused,
    Offline,

    /// <summary>Paper jam or out of paper, toner, an open door, an error, or someone has to step in.</summary>
    NeedsAttention,

    /// <summary>Windows could not read it in time, usually because its print server does not answer.</summary>
    NotResponding,
}

/// <summary>One document waiting in the queue of a printer.</summary>
public sealed record PrintJobInfo(int Id, string Document, string Owner, int Pages);

/// <summary>A printer as Windows lists it, with the documents waiting for it.</summary>
public sealed record PrinterInfo(
    string Name,
    string Driver,
    string Port,
    bool IsDefault,
    PrinterState State,
    IReadOnlyList<PrintJobInfo> Jobs);

/// <summary>Turns the status bits of a Windows printer (<c>PRINTER_STATUS_*</c>) into a <see cref="PrinterState"/>.</summary>
public static class PrinterStates
{
    private const uint Paused = 0x1;
    private const uint Error = 0x2;
    private const uint PaperJam = 0x8;
    private const uint PaperOut = 0x10;
    private const uint PaperProblem = 0x40;
    private const uint Offline = 0x80;
    private const uint IoActive = 0x100;
    private const uint Busy = 0x200;
    private const uint Printing = 0x400;
    private const uint OutputBinFull = 0x800;
    private const uint NotAvailable = 0x1000;
    private const uint Processing = 0x4000;
    private const uint NoToner = 0x40000;
    private const uint UserIntervention = 0x100000;
    private const uint OutOfMemory = 0x200000;
    private const uint DoorOpen = 0x400000;

    private const uint AttentionBits = Error | PaperJam | PaperOut | PaperProblem | OutputBinFull | NoToner | UserIntervention | OutOfMemory | DoorOpen;
    private const uint WorkingBits = IoActive | Busy | Printing | Processing;

    /// <summary>The most serious thing wins: offline, then a problem, then paused, then busy.</summary>
    public static PrinterState FromFlags(uint flags)
    {
        if ((flags & (Offline | NotAvailable)) != 0)
        {
            return PrinterState.Offline;
        }

        if ((flags & AttentionBits) != 0)
        {
            return PrinterState.NeedsAttention;
        }

        if ((flags & Paused) != 0)
        {
            return PrinterState.Paused;
        }

        return (flags & WorkingBits) != 0 ? PrinterState.Printing : PrinterState.Ready;
    }
}
