using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Cli.Tests;

public sealed class RestoreCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoCliTests", Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly SafetyServices _services;

    public RestoreCommandTests()
    {
        Directory.CreateDirectory(_root);
        var environment = new PathEnvironment
        {
            WindowsDirectory = Path.Combine(_root, "Windows"),
            ProgramDirectories = [Path.Combine(_root, "Program Files")],
        };
        _services = SafetyServices.Create(Path.Combine(_root, "Data"), environment, new NoRegistry());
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
    }

    private int Run(params string[] args) =>
        CommandRunner.Run(["restore", .. args], new StringReader("yes" + Environment.NewLine), _output, _error, () => _services);

    [Fact]
    public void WithNothingDeleted_SaysSo()
    {
        Assert.Equal(CommandRunner.Success, Run());
        Assert.Contains("Nothing was deleted with a backup", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ANumberNotInTheList_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run("3"));
        Assert.Contains("is not a number from the list", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheUsageListsTheCommand()
    {
        CommandRunner.Run(["help"], new StringReader(string.Empty), _output, _error, () => _services);
        Assert.Contains("restore [<number>... [--apply]]", _output.ToString(), StringComparison.Ordinal);
    }

    private sealed class NoRegistry : IRegistryStore
    {
        public bool KeyExists(RegistryKeyPath key) => false;

        public void Export(RegistryKeyPath key, string regFile) => throw new NotSupportedException();

        public void DeleteTree(RegistryKeyPath key) => throw new NotSupportedException();
    }
}
