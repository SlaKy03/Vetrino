using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Cli.Tests;

public sealed class RepairCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoCliRepairs", Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly SafetyServices _services;
    private readonly RecordingExecutor _executor = new();

    public RepairCommandTests()
    {
        Directory.CreateDirectory(_root);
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

    private RepairPlanner Planner(bool administrator)
    {
        var system = Path.Combine(_root, "Windows", "System32");
        Directory.CreateDirectory(system);
        foreach (var tool in new[] { "sfc.exe", "dism.exe", "net.exe", "ipconfig.exe", "netsh.exe" })
        {
            File.WriteAllText(Path.Combine(system, tool), "x");
        }

        var environment = new RepairEnvironment
        {
            IsWindows = true,
            IsAdministrator = administrator,
            SystemDirectory = system,
            WindowsDirectory = Path.Combine(_root, "Windows"),
            UserTempDirectory = Path.Combine(_root, "UserTemp"),
            WindowsTempDirectory = Path.Combine(_root, "Windows", "Temp"),
        };
        return new RepairPlanner(environment, _executor, _services.Deleter);
    }

    private int Run(string typed, bool administrator, params string[] args) =>
        CommandRunner.Run(
            ["repair", .. args],
            new StringReader(typed + Environment.NewLine),
            _output,
            _error,
            () => _services,
            repairPlanner: _ => Planner(administrator));

    [Fact]
    public void WithoutAName_ListsTheRepairs()
    {
        Assert.Equal(CommandRunner.Success, Run(string.Empty, true));

        var text = _output.ToString();
        foreach (var info in RepairCatalog.All)
        {
            Assert.Contains(info.CliName, text, StringComparison.Ordinal);
            Assert.Contains(info.Title, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void UnknownRepair_IsAUsageErrorThatNamesIt()
    {
        Assert.Equal(CommandRunner.UsageError, Run(string.Empty, true, "explode"));

        Assert.Contains("explode", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownOption_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run(string.Empty, true, "sfc", "--now"));

        Assert.Contains("--now", _error.ToString(), StringComparison.Ordinal);
        Assert.Empty(_executor.Calls);
    }

    [Fact]
    public void WithoutApply_OnlyShowsThePlan()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "network"));

        var text = _output.ToString();
        Assert.Contains("netsh.exe winsock reset", text, StringComparison.Ordinal);
        Assert.Contains("TCP/IP settings", text, StringComparison.Ordinal);
        Assert.Contains("--apply", text, StringComparison.Ordinal);
        Assert.Empty(_executor.Calls);
    }

    [Fact]
    public void Apply_WithYes_RunsTheCommandsAndSaysARestartIsNeeded()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "network", "--apply"));

        Assert.Equal(["ipconfig.exe /flushdns", "netsh.exe winsock reset", "netsh.exe int ip reset"], _executor.Calls);
        var text = _output.ToString();
        Assert.Contains("Done: 3", text, StringComparison.Ordinal);
        Assert.Contains("Restart the PC", text, StringComparison.Ordinal);
        Assert.Contains("ipconfig output", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("y")]
    [InlineData("no")]
    public void Apply_WithoutTheFullWord_RunsNothing(string typed)
    {
        Run(typed, true, "dns", "--apply");

        Assert.Empty(_executor.Calls);
        Assert.Contains("Cancelled", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutAdministratorRights_NothingRunsAndTheReasonIsShown()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", false, "sfc", "--apply"));

        Assert.Empty(_executor.Calls);
        Assert.Contains("administrator", _output.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ACommandThatFails_MakesTheExitCodeAFailure()
    {
        _executor.ExitCode = 1;

        Assert.Equal(CommandRunner.Failure, Run("yes", true, "dns", "--apply"));

        Assert.Contains("exit code 1", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_IsWrittenToTheActionLog()
    {
        Run("yes", true, "dns", "--apply");

        var entries = Vetrino.Core.Safety.Logging.JsonLinesActionLog.ReadFile(_services.Log.FileFor(DateTimeOffset.Now));
        var entry = Assert.Single(entries);
        Assert.Equal(ChangeKind.RunCommand, entry.Kind);
        Assert.Equal(ChangeOutcome.Applied, entry.Outcome);
    }

    [Fact]
    public void Report_WithActions_ListsWhatWasDone()
    {
        Run("yes", true, "dns", "--apply");
        var folder = Path.Combine(_root, "Reports");

        var exit = CommandRunner.Run(
            ["report", "--actions", "1"],
            TextReader.Null,
            _output,
            _error,
            () => _services,
            overviewSource: () => new FakeOverviewSource(),
            reportDirectory: folder);

        Assert.Equal(CommandRunner.Success, exit);
        var html = File.ReadAllText(Assert.Single(Directory.GetFiles(folder)));
        Assert.Contains("ipconfig.exe /flushdns", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Report_WithoutActions_DoesNotListThem()
    {
        Run("yes", true, "dns", "--apply");
        var folder = Path.Combine(_root, "Reports");

        CommandRunner.Run(["report"], TextReader.Null, _output, _error, () => _services, overviewSource: () => new FakeOverviewSource(), reportDirectory: folder);

        Assert.DoesNotContain("ipconfig.exe", File.ReadAllText(Assert.Single(Directory.GetFiles(folder))), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--actions")]
    [InlineData("--actions", "0")]
    [InlineData("--actions", "many")]
    public void Report_ActionsNeedsANumberOfDays(params string[] extra)
    {
        var exit = CommandRunner.Run(["report", .. extra], TextReader.Null, _output, _error, overviewSource: () => new FakeOverviewSource(), reportDirectory: _root);

        Assert.Equal(CommandRunner.UsageError, exit);
        Assert.Contains("--actions", _error.ToString(), StringComparison.Ordinal);
    }

    private sealed class RecordingExecutor : ICommandExecutor
    {
        public List<string> Calls { get; } = [];

        public int ExitCode { get; set; }

        public CommandResult Run(string programPath, string arguments, Action<string>? onLine)
        {
            Calls.Add($"{Path.GetFileName(programPath)} {arguments}");
            var line = Path.GetFileNameWithoutExtension(programPath) + " output";
            onLine?.Invoke(line);
            return new CommandResult(ExitCode, line);
        }
    }

    private sealed class NoRegistry : IRegistryStore
    {
        public bool KeyExists(RegistryKeyPath key) => false;

        public void Export(RegistryKeyPath key, string regFile) => throw new NotSupportedException();

        public void DeleteTree(RegistryKeyPath key) => throw new NotSupportedException();
    }
}
