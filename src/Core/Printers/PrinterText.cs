using Vetrino.Core.Localization;
using Vetrino.Core.Repairs.Services;

namespace Vetrino.Core.Printers;

/// <summary>Translated words for printers, their queues and the spooler, for the window and the console.</summary>
public static class PrinterText
{
    public static string State(PrinterState state) => Text.Get(state switch
    {
        PrinterState.Ready => TextKeys.PrintersStateReady,
        PrinterState.Printing => TextKeys.PrintersStatePrinting,
        PrinterState.Paused => TextKeys.PrintersStatePaused,
        PrinterState.Offline => TextKeys.PrintersStateOffline,
        PrinterState.NeedsAttention => TextKeys.PrintersStateAttention,
        PrinterState.NotResponding => TextKeys.PrintersStateNotResponding,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    });

    public static string Jobs(PrinterInfo printer) => printer.Jobs.Count == 0
        ? Text.Get(TextKeys.PrintersNoJobs)
        : Text.Format(TextKeys.PrintersJobCount, printer.Jobs.Count);

    public static string Spooler(ServiceStatus? status) => Text.Get(status switch
    {
        null => TextKeys.PrintersSpoolerMissing,
        { IsDisabled: true, State: ServiceState.Stopped } => TextKeys.PrintersSpoolerDisabled,
        { State: ServiceState.Running } => TextKeys.PrintersSpoolerRunning,
        { State: ServiceState.Stopped } => TextKeys.PrintersSpoolerStopped,
        _ => TextKeys.PrintersSpoolerChanging,
    });
}
