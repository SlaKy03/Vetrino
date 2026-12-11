using Vetrino.Core.Localization;
using Vetrino.Core.Printers.Windows;
using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Services;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Printers;

/// <summary>The printers and the state of the print spooler, read together.</summary>
public sealed record PrintersScan(IReadOnlyList<PrinterInfo>? Printers, ServiceStatus? Spooler)
{
    /// <summary>The documents waiting over all printers.</summary>
    public int TotalJobs => Printers?.Sum(p => p.Jobs.Count) ?? 0;
}

/// <summary>
/// Reads the printers and builds the <see cref="ActionPlan"/> of each action. A plan only lists changes:
/// simulation, confirmation, the log and the safety checks are done by <see cref="ActionRunner"/>.
/// The spooler is only stopped and started through <see cref="IServiceControl"/>.
/// </summary>
public sealed class PrinterPlanner
{
    /// <summary>The name of the Windows print spooler service.</summary>
    public const string SpoolerService = "Spooler";

    private readonly RepairEnvironment _environment;
    private readonly IPrintSystem _printing;
    private readonly IServiceControl _services;

    public PrinterPlanner(RepairEnvironment environment, IPrintSystem printing, IServiceControl services)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(printing);
        ArgumentNullException.ThrowIfNull(services);

        _environment = environment;
        _printing = printing;
        _services = services;
    }

    /// <summary>A planner for the running system.</summary>
    public static PrinterPlanner CreateDefault()
    {
        IPrintSystem printing = OperatingSystem.IsWindows() ? new WindowsPrintSystem() : new UnavailablePrintSystem();
        IServiceControl services = OperatingSystem.IsWindows() ? new WindowsServiceControl() : new UnavailableServiceControl();
        return new PrinterPlanner(RepairEnvironment.FromSystem(), printing, services);
    }

    /// <summary>Reads the printers and the spooler. Changes nothing.</summary>
    public PrintersScan Scan() => new(_printing.ListPrinters(), _services.GetStatus(SpoolerService));

    /// <summary>Stops the spooler (and the services that depend on it) and starts it again.</summary>
    public ActionPlan RestartSpooler() => new(
        Text.Get(TextKeys.PrintersRestartTitle),
        [
            ServiceChange.Stop(SpoolerService, _services, _environment),
            ServiceChange.Start(SpoolerService, _services, _environment),
            .. ServiceChange.StartDependents([SpoolerService], _services, _environment),
        ]);

    /// <summary>Empties the queue of each named printer.</summary>
    public ActionPlan ClearQueues(IEnumerable<string> printerNames)
    {
        ArgumentNullException.ThrowIfNull(printerNames);

        return new ActionPlan(
            Text.Get(TextKeys.PrintersClearTitle),
            printerNames
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(name => (IChange)new PurgeQueueChange(name, _printing, _environment)));
    }
}
