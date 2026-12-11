using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Printers;

/// <summary>
/// Removes every document waiting in the queue of one printer, through the print spooler. The printer, its
/// driver and its settings are not touched; the documents are gone and must be printed again.
/// </summary>
public sealed class PurgeQueueChange : IIrreversibleChange
{
    private readonly IPrintSystem _printing;
    private readonly RepairEnvironment _environment;

    internal PurgeQueueChange(string printerName, IPrintSystem printing, RepairEnvironment environment)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);
        Target = printerName;
        _printing = printing;
        _environment = environment;
    }

    public ChangeKind Kind => ChangeKind.PurgePrintQueue;

    /// <summary>The name of the printer.</summary>
    public string Target { get; }

    /// <summary>
    /// A connection to a printer shared by a print server is named <c>\\server\printer</c>. Its queue is on the
    /// server and is the same for everybody, so emptying it also removes other people's documents.
    /// </summary>
    public bool IsShared => Target.StartsWith(@"\\", StringComparison.Ordinal);

    public string Warning => Text.Get(IsShared ? TextKeys.PrintersPurgeSharedWarning : TextKeys.PrintersPurgeWarning);

    public ChangeCheck Check()
    {
        if (!_environment.IsWindows)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNotWindows));
        }

        // Emptying a queue needs the right to manage the printer, which a normal user does not have.
        if (!_environment.IsAdministrator)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNeedsAdmin));
        }

        if (_printing.ListPrinters() is not { } printers)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.PrintersUnreadable));
        }

        var printer = Find(printers);
        if (printer is null)
        {
            return ChangeCheck.NotFound(Text.Format(TextKeys.PrintersNotFound, Target));
        }

        // Its queue could not be read, so whether documents wait in it is not known: nothing is cleared blindly.
        if (printer.State == PrinterState.NotResponding)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.PrintersReasonNotResponding));
        }

        return printer.Jobs.Count == 0
            ? ChangeCheck.NotFound(Text.Get(TextKeys.PrintersQueueEmpty))
            : ChangeCheck.Ready;
    }

    public string? Apply()
    {
        var waiting = _printing.ListPrinters() is { } printers ? Find(printers)?.Jobs.Count : null;
        try
        {
            _printing.PurgeQueue(Target);
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidOperationException(Text.Format(TextKeys.PrintersPurgeRefused, Target, ex.Message), ex);
        }

        return waiting is { } count ? Text.Format(TextKeys.PrintersDetailPurged, count) : null;
    }

    private PrinterInfo? Find(IReadOnlyList<PrinterInfo> printers) =>
        printers.FirstOrDefault(p => string.Equals(p.Name, Target, StringComparison.OrdinalIgnoreCase));
}
