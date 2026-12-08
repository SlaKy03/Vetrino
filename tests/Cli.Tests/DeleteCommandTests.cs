using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Cli.Tests;

public sealed class DeleteCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoCliTests", Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly SafetyServices _services;

    public DeleteCommandTests()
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

    private string CreateFile(string relative)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "content");
        return path;
    }

    private int Run(string typed, params string[] args) =>
        CommandRunner.Run(["delete", .. args], new StringReader(typed + Environment.NewLine), _output, _error, () => _services);

    [Fact]
    public void WithoutApply_OnlySimulates()
    {
        var file = CreateFile(@"Program Files\Old\a.txt");

        Assert.Equal(CommandRunner.Success, Run("yes", file));

        Assert.True(File.Exists(file));
        Assert.Contains("--apply", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_WithYes_DeletesAndReportsTheBackup()
    {
        var file = CreateFile(@"Program Files\Old\a.txt");

        Assert.Equal(CommandRunner.Success, Run("yes", file, "--apply"));

        Assert.False(File.Exists(file));
        Assert.Contains(".zip", _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("y")]
    [InlineData("no")]
    public void Apply_WithoutTheFullWord_Cancels(string typed)
    {
        var file = CreateFile(@"Program Files\Old\a.txt");

        Run(typed, file, "--apply");

        Assert.True(File.Exists(file));
    }

    [Fact]
    public void Apply_ListsWhatWillChangeBeforeAsking()
    {
        var file = CreateFile(@"Program Files\Old\a.txt");

        Run("no", "--apply", file);

        var text = _output.ToString();
        Assert.True(text.IndexOf("a.txt", StringComparison.Ordinal) < text.IndexOf("yes", StringComparison.Ordinal));
    }

    [Fact]
    public void ProtectedTarget_IsShownAsSkipped()
    {
        var file = CreateFile(@"Windows\System32\kernel.dll");

        Run("yes", file, "--apply");

        Assert.True(File.Exists(file));
        Assert.Contains("protected", _output.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NoTarget_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run("yes", "--apply"));
        Assert.NotEmpty(_error.ToString());
    }

    private sealed class NoRegistry : IRegistryStore
    {
        public bool KeyExists(RegistryKeyPath key) => false;

        public void Export(RegistryKeyPath key, string regFile) => throw new NotSupportedException();

        public void DeleteTree(RegistryKeyPath key) => throw new NotSupportedException();
    }
}
