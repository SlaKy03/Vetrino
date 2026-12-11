using System.Runtime.Versioning;
using Vetrino.Core.Printers;
using Vetrino.Core.Printers.Windows;
using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Services;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Protection;
using Vetrino.Core.Tests.Repairs;
using Vetrino.Core.Tests.Safety;

namespace Vetrino.Core.Tests.Printers;

/// <summary>Printers and queues in memory. Records what it is asked to clear.</summary>
internal sealed class FakePrintSystem : IPrintSystem
{
    public List<PrinterInfo>? Printers { get; set; } =
    [
        new("Office laser", "Generic driver", "IP_10.0.0.5", true, PrinterState.Ready,
            [new PrintJobInfo(1, "Invoice.pdf", "anna", 2), new PrintJobInfo(2, "Report.docx", "marco", 10)]),
        new("Front desk", "Generic driver", "USB001", false, PrinterState.Offline, []),
    ];

    public List<string> Purged { get; } = [];

    public Exception? Failure { get; init; }

    public IReadOnlyList<PrinterInfo>? ListPrinters() => Printers;

    public void PurgeQueue(string printerName)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Purged.Add(printerName);
        Printers = [.. Printers!.Select(p => p.Name == printerName ? p with { Jobs = [] } : p)];
    }
}

public sealed class PrinterTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly SafetyServices _safety;
    private readonly FakePrintSystem _printing = new();
    private readonly FakeServices _services = new();

    public PrinterTests()
    {
        _services.Services["Spooler"] = new ServiceStatus(ServiceState.Running, false);
        _safety = SafetyServices.Create(_temp.Combine("Data"), new PathEnvironment { WindowsDirectory = _temp.Combine("Windows") }, new FakeRegistryStore());
    }

    public void Dispose() => _temp.Dispose();

    private PrinterPlanner Planner(bool administrator = true, bool windows = true) =>
        new(new RepairEnvironment { IsWindows = windows, IsAdministrator = administrator }, _printing, _services);

    private RunReport Run(ActionPlan plan, ExecutionMode mode, bool confirm = true) =>
        _safety.CreateRunner(new FakePrompt(confirm)).Run(plan, mode);

    [Fact]
    public void Scan_ListsThePrintersAndTheSpooler()
    {
        var scan = Planner().Scan();

        Assert.Equal(2, scan.Printers!.Count);
        Assert.Equal(2, scan.TotalJobs);
        Assert.Equal(ServiceState.Running, scan.Spooler!.State);
    }

    [Fact]
    public void Scan_WhenTheSpoolerCannotBeAsked_HasNoPrinters()
    {
        _printing.Printers = null;

        var scan = Planner().Scan();

        Assert.Null(scan.Printers);
        Assert.Equal(0, scan.TotalJobs);
    }

    [Fact]
    public void ClearQueue_Simulated_ChangesNothing()
    {
        var report = Run(Planner().ClearQueues(["Office laser"]), ExecutionMode.Simulate);

        Assert.Equal(ChangeOutcome.Simulated, Assert.Single(report.Results).Outcome);
        Assert.Empty(_printing.Purged);
    }

    [Fact]
    public void ClearQueue_Applied_AfterConfirmation_EmptiesTheQueueAndLogsIt()
    {
        var report = Run(Planner().ClearQueues(["Office laser"]), ExecutionMode.Apply);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeKind.PurgePrintQueue, result.Kind);
        Assert.Equal(ChangeOutcome.Applied, result.Outcome);
        Assert.Contains("2 document(s)", result.Detail, StringComparison.Ordinal);
        Assert.Equal(["Office laser"], _printing.Purged);
    }

    [Fact]
    public void ClearQueue_NotConfirmed_IsCancelled()
    {
        var report = Run(Planner().ClearQueues(["Office laser"]), ExecutionMode.Apply, confirm: false);

        Assert.Equal(ChangeOutcome.Cancelled, Assert.Single(report.Results).Outcome);
        Assert.Empty(_printing.Purged);
    }

    [Fact]
    public void ClearQueue_WithoutAdministratorRights_IsBlocked()
    {
        var report = Run(Planner(administrator: false).ClearQueues(["Office laser"]), ExecutionMode.Apply);

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
        Assert.Empty(_printing.Purged);
    }

    [Fact]
    public void ClearQueue_NotOnWindows_IsBlocked()
    {
        var report = Run(Planner(windows: false).ClearQueues(["Office laser"]), ExecutionMode.Apply);

        Assert.Equal(ChangeOutcome.Blocked, Assert.Single(report.Results).Outcome);
    }

    [Fact]
    public void ClearQueue_OfAnEmptyQueueOrAnUnknownPrinter_IsNotFound()
    {
        var report = Run(Planner().ClearQueues(["Front desk", "No such printer"]), ExecutionMode.Apply);

        Assert.All(report.Results, r => Assert.Equal(ChangeOutcome.NotFound, r.Outcome));
        Assert.Empty(_printing.Purged);
    }

    [Fact]
    public void ClearQueue_FindsThePrinterWhateverTheCase()
    {
        var report = Run(Planner().ClearQueues(["office LASER"]), ExecutionMode.Apply);

        Assert.Equal(ChangeOutcome.Applied, Assert.Single(report.Results).Outcome);
    }

    [Fact]
    public void ClearQueue_WhenWindowsRefuses_FailsWithTheReason()
    {
        var printing = new FakePrintSystem { Failure = new InvalidOperationException("Access is denied") };
        var planner = new PrinterPlanner(new RepairEnvironment { IsWindows = true, IsAdministrator = true }, printing, _services);

        var report = Run(planner.ClearQueues(["Office laser"]), ExecutionMode.Apply);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Failed, result.Outcome);
        Assert.Contains("Access is denied", result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void ClearQueues_ListsEachPrinterOnce()
    {
        var plan = Planner().ClearQueues(["Office laser", "office laser"]);

        Assert.Single(plan.Changes);
    }

    [Fact]
    public void RestartSpooler_StopsAndStartsItThroughTheServiceControl()
    {
        var report = Run(Planner().RestartSpooler(), ExecutionMode.Apply);

        Assert.Equal(["stop Spooler", "start Spooler"], _services.Calls);
        Assert.Equal([ChangeKind.StopService, ChangeKind.StartService], report.Results.Select(r => r.Kind));
        Assert.All(report.Results, r => Assert.Equal(ChangeOutcome.Applied, r.Outcome));
    }

    [Fact]
    public void RestartSpooler_StartsAgainTheServicesThatDependOnIt()
    {
        _services.Services["PCPrintProvider"] = new ServiceStatus(ServiceState.Running, false);
        _services.Dependents["Spooler"] = ["PCPrintProvider"];

        var report = Run(Planner().RestartSpooler(), ExecutionMode.Apply);

        Assert.Equal(["stop Spooler", "start Spooler", "start PCPrintProvider"], _services.Calls);
        Assert.Equal(ServiceState.Running, _services.Services["PCPrintProvider"].State);
        Assert.Equal(3, report.Count(ChangeOutcome.Applied));
    }

    [Theory]
    [InlineData("Office laser", false)]
    [InlineData(@"\\PRINTSRV\Floor2", true)]
    [InlineData(@"\Odd name", false)]
    public void ClearQueues_WarnsAboutOtherPeoplesDocumentsOnASharedPrinter(string name, bool shared)
    {
        var change = Assert.IsType<PurgeQueueChange>(Planner().ClearQueues([name]).Changes.Single());

        Assert.Equal(shared, change.IsShared);
        Assert.Equal(shared, change.Warning.Contains("other users", StringComparison.Ordinal));
        Assert.Contains("printed again", change.Warning, StringComparison.Ordinal);
    }

    [Fact]
    public void RestartSpooler_Simulated_ChangesNothing()
    {
        Run(Planner().RestartSpooler(), ExecutionMode.Simulate);

        Assert.Empty(_services.Calls);
    }

    [Fact]
    public void RestartSpooler_WithoutAdministratorRights_IsBlocked()
    {
        var report = Run(Planner(administrator: false).RestartSpooler(), ExecutionMode.Apply);

        Assert.All(report.Results, r => Assert.Equal(ChangeOutcome.Blocked, r.Outcome));
        Assert.Empty(_services.Calls);
    }

    [Theory]
    [InlineData(0u, PrinterState.Ready)]
    [InlineData(0x1u, PrinterState.Paused)]
    [InlineData(0x80u, PrinterState.Offline)]
    [InlineData(0x1000u, PrinterState.Offline)]
    [InlineData(0x8u, PrinterState.NeedsAttention)]
    [InlineData(0x10u, PrinterState.NeedsAttention)]
    [InlineData(0x400u, PrinterState.Printing)]
    [InlineData(0x401u, PrinterState.Paused)]
    [InlineData(0x88u, PrinterState.Offline)]
    public void Flags_BecomeTheMostSeriousState(uint flags, PrinterState expected)
    {
        Assert.Equal(expected, PrinterStates.FromFlags(flags));
    }

    [Fact]
    public void EveryState_HasText()
    {
        foreach (var state in Enum.GetValues<PrinterState>())
        {
            Assert.False(PrinterText.State(state).StartsWith('['), state.ToString());
        }
    }

    [Fact]
    public void Unavailable_HasNoPrintersAndCannotClear()
    {
        var system = new UnavailablePrintSystem();

        Assert.Null(system.ListPrinters());
        Assert.Throws<InvalidOperationException>(() => system.PurgeQueue("x"));
    }

    // Only reads: no test clears a real queue. The list may be empty, but it must be readable.
    [Fact]
    [SupportedOSPlatform("windows")]
    public void WindowsPrintSystem_ReadsTheRealPrinters()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var printers = new WindowsPrintSystem().ListPrinters();

        Assert.NotNull(printers);
        Assert.All(printers, p => Assert.False(string.IsNullOrWhiteSpace(p.Name)));
    }

    [Fact]
    public void ClearQueues_APrinterThatDidNotAnswerIsNotClearedBlindly()
    {
        _printing.Printers = [new("Branch office", string.Empty, string.Empty, false, PrinterState.NotResponding, [])];

        var report = Run(Planner().ClearQueues(["Branch office"]), ExecutionMode.Apply);

        var result = Assert.Single(report.Results);
        Assert.Equal(ChangeOutcome.Blocked, result.Outcome);
        Assert.Contains("did not answer in time", result.Detail, StringComparison.Ordinal);
        Assert.Empty(_printing.Purged);
    }

    [Fact]
    public void State_NotRespondingHasItsOwnWords()
    {
        Assert.Equal("Not responding", PrinterText.State(PrinterState.NotResponding));
    }
}
