using Vetrino.Core.Localization;

namespace Vetrino.Core.Printers;

/// <summary>
/// The printers of this PC and their queues, as the print spooler reports them. Windows and the tests each
/// have their own implementation.
/// </summary>
public interface IPrintSystem
{
    /// <summary>The printers with their waiting documents, or null when the spooler cannot be asked (for example it is stopped).</summary>
    IReadOnlyList<PrinterInfo>? ListPrinters();

    /// <summary>Removes every waiting document of one printer. Throws <see cref="InvalidOperationException"/> when Windows refuses.</summary>
    void PurgeQueue(string printerName);
}

/// <summary>Used where there is no Windows spooler (not Windows): nothing can be listed or cleared.</summary>
public sealed class UnavailablePrintSystem : IPrintSystem
{
    public IReadOnlyList<PrinterInfo>? ListPrinters() => null;

    public void PurgeQueue(string printerName) =>
        throw new InvalidOperationException(Text.Get(TextKeys.SafetyReasonNotWindows));
}
