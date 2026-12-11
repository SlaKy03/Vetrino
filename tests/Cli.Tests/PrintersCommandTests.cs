using Vetrino.Core.Printers;
using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Services;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Cli.Tests;

public sealed class PrintersCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoCliPrinters", Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly SafetyServices _services;
    private readonly Printing _printing = new();
    private readonly Spooler _spooler = new();

    public PrintersCommandTests()
    {
        _services = SafetyServices.Create(Path.Combine(_root, "Data"), new PathEnvironment { WindowsDirectory = Path.Combine(_root, "Windows") }, new NoRegistry());
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private int Run(string typed, params string[] args) =>
        CommandRunner.Run(
            ["printers", .. args],
            new StringReader(typed + Environment.NewLine),
            _output,
            _error,
            () => _services,
            printerPlanner: _ => new PrinterPlanner(new RepairEnvironment { IsWindows = true, IsAdministrator = true }, _printing, _spooler));

    [Fact]
    public void WithoutAnAction_ListsThePrintersAndChangesNothing()
    {
        Assert.Equal(CommandRunner.Success, Run(string.Empty));

        var text = _output.ToString();
        Assert.Contains("Office laser", text, StringComparison.Ordinal);
        Assert.Contains("Invoice.pdf", text, StringComparison.Ordinal);
        Assert.Contains("1 waiting", text, StringComparison.Ordinal);
        Assert.Empty(_printing.Purged);
    }

    [Fact]
    public void Clear_WithoutApply_OnlySimulates()
    {
        Assert.Equal(CommandRunner.Success, Run(string.Empty, "clear", "Office laser"));
        Assert.Empty(_printing.Purged);
    }

    [Fact]
    public void Clear_WithApply_ClearsAfterConfirmation()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", "clear", "Office laser", "--apply"));
        Assert.Equal(["Office laser"], _printing.Purged);
    }

    [Fact]
    public void Clear_SaysBeforeAskingThatTheDocumentsAreLost()
    {
        Run("no", "clear", "Office laser", "--apply");

        Assert.Contains("This cannot be undone", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("must be printed again", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Clear_WithApply_NotConfirmed_ChangesNothing()
    {
        Assert.Equal(CommandRunner.Success, Run("no", "clear", "Office laser", "--apply"));
        Assert.Empty(_printing.Purged);
    }

    [Fact]
    public void ClearAll_ClearsEveryQueueThatHasDocuments()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", "clear", "--all", "--apply"));
        Assert.Equal(["Office laser"], _printing.Purged);
    }

    [Fact]
    public void Clear_WithoutAName_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run(string.Empty, "clear"));
    }

    [Fact]
    public void Restart_WithApply_RestartsTheSpooler()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", "restart", "--apply"));
        Assert.Equal(["stop", "start"], _spooler.Calls);
    }

    [Fact]
    public void AnUnknownAction_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run(string.Empty, "format"));
        Assert.Equal(CommandRunner.UsageError, Run(string.Empty, "--apply"));
    }

    private sealed class NoRegistry : IRegistryStore
    {
        public bool KeyExists(RegistryKeyPath key) => false;

        public void Export(RegistryKeyPath key, string regFile) => throw new NotSupportedException();

        public void DeleteTree(RegistryKeyPath key) => throw new NotSupportedException();
    }

    private sealed class Printing : IPrintSystem
    {
        public List<string> Purged { get; } = [];

        public IReadOnlyList<PrinterInfo>? ListPrinters() =>
        [
            new("Office laser", "Generic driver", "USB001", true, PrinterState.Ready, [new PrintJobInfo(1, "Invoice.pdf", "anna", 2)]),
            new("Front desk", "Generic driver", "USB002", false, PrinterState.Ready, []),
        ];

        public void PurgeQueue(string printerName) => Purged.Add(printerName);
    }

    private sealed class Spooler : IServiceControl
    {
        public List<string> Calls { get; } = [];

        private ServiceState _state = ServiceState.Running;

        public ServiceStatus? GetStatus(string name) => new(_state, false);

        public void Stop(string name, TimeSpan timeout)
        {
            Calls.Add("stop");
            _state = ServiceState.Stopped;
        }

        public void Start(string name, TimeSpan timeout)
        {
            Calls.Add("start");
            _state = ServiceState.Running;
        }
    }
}
