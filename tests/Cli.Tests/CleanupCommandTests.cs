using Vetrino.Core.Cleanup;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Cli.Tests;

public sealed class CleanupCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoCliCleanup", Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly SafetyServices _services;
    private readonly Bin _bin = new();

    public CleanupCommandTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "UserTemp"));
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

    private CleanupPlanner Planner() => new(
        new RepairEnvironment
        {
            IsWindows = true,
            IsAdministrator = false,
            WindowsDirectory = Path.Combine(_root, "Windows"),
            SystemDirectory = Path.Combine(_root, "Windows", "System32"),
            UserTempDirectory = Path.Combine(_root, "UserTemp"),
            WindowsTempDirectory = Path.Combine(_root, "Windows", "Temp"),
        },
        _services.Deleter,
        _services.Backups,
        _bin);

    private int Run(string typed, params string[] args) =>
        CommandRunner.Run(
            ["cleanup", .. args],
            new StringReader(typed + Environment.NewLine),
            _output,
            _error,
            () => _services,
            cleanupPlanner: _ => Planner());

    [Fact]
    public void WithoutAnArea_MeasuresAndChangesNothing()
    {
        Assert.Equal(CommandRunner.Success, Run(string.Empty));

        var text = _output.ToString();
        Assert.Contains("Space that can be freed:", text, StringComparison.Ordinal);
        Assert.Contains("Recycle Bin", text, StringComparison.Ordinal);
        Assert.Contains("Administrator rights are needed", text, StringComparison.Ordinal);
        Assert.Equal(0, _bin.Emptied);
    }

    [Fact]
    public void AnUnknownArea_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run(string.Empty, "everything"));
        Assert.Contains("everything", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutApply_OnlySimulates()
    {
        Assert.Equal(CommandRunner.Success, Run(string.Empty, "bin"));
        Assert.Equal(0, _bin.Emptied);
    }

    [Fact]
    public void WithApply_EmptiesTheBinAfterConfirmation()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", "bin", "--apply"));
        Assert.Equal(1, _bin.Emptied);
        Assert.Contains("Removed from the chosen areas: 4 KB.", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void All_LeavesOutWhatCannotBeCleaned()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", "all", "--apply"));

        Assert.Equal(1, _bin.Emptied);
        Assert.DoesNotContain("Administrator rights are needed", _output.ToString(), StringComparison.Ordinal);
    }

    private sealed class NoRegistry : IRegistryStore
    {
        public bool KeyExists(RegistryKeyPath key) => false;

        public void Export(RegistryKeyPath key, string regFile) => throw new NotSupportedException();

        public void DeleteTree(RegistryKeyPath key) => throw new NotSupportedException();
    }

    private sealed class Bin : IRecycleBin
    {
        private RecycleBinContent _content = new(4096, 2);

        public int Emptied { get; private set; }

        public RecycleBinContent? Query() => _content;

        public void Empty()
        {
            Emptied++;
            _content = new RecycleBinContent(0, 0);
        }
    }
}
