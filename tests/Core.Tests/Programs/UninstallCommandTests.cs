using Vetrino.Core.Programs;

namespace Vetrino.Core.Tests.Programs;

public class UninstallCommandTests
{
    private const string Code = "{23170F69-40C1-2702-2409-000001000000}";

    [Theory]
    [InlineData(@"""C:\Program Files\Tool\unins000.exe""", @"C:\Program Files\Tool\unins000.exe", "")]
    [InlineData(@"""C:\Program Files\Tool\unins000.exe"" /SILENT", @"C:\Program Files\Tool\unins000.exe", "/SILENT")]
    [InlineData(@"C:\Program Files\Tool\uninstall.exe", @"C:\Program Files\Tool\uninstall.exe", "")]
    [InlineData(@"C:\Program Files\Tool\uninstall.exe /x --keep", @"C:\Program Files\Tool\uninstall.exe", "/x --keep")]
    public void Parse_SplitsProgramAndArguments(string commandLine, string program, string arguments)
    {
        var command = UninstallCommand.Parse(commandLine);

        Assert.NotNull(command);
        Assert.Equal(program, command.Program);
        Assert.Equal(arguments, command.Arguments);
        Assert.False(command.IsWindowsInstaller);
    }

    [Fact]
    public void Parse_AFolderNamedLikeAProgram_PicksTheFileThatExists()
    {
        const string line = @"C:\Program Files\Tool.exe Suite\remove.exe /x";

        var command = UninstallCommand.Parse(line, path => path.EndsWith("remove.exe", StringComparison.Ordinal));
        var unknown = UninstallCommand.Parse(line, _ => false);

        Assert.Equal(@"C:\Program Files\Tool.exe Suite\remove.exe", command!.Program);
        Assert.Equal("/x", command.Arguments);
        Assert.Equal(@"C:\Program Files\Tool.exe", unknown!.Program);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"""C:\Unclosed\quote.exe")]
    [InlineData(@"C:\Tool\remove.bat")]
    [InlineData(@"""C:\Tool\remove.cmd"" /x")]
    [InlineData(@"C:\Tool\readme.txt")]
    public void Parse_RefusesWhatIsNotAProgram(string? commandLine) =>
        Assert.Null(UninstallCommand.Parse(commandLine));

    [Theory]
    [InlineData("MsiExec.exe /I" + Code)]
    [InlineData("MsiExec.exe /X" + Code)]
    [InlineData(@"C:\Windows\System32\msiexec.exe /qn /x " + Code)]
    public void Msi_AlwaysUsesMsiexecRemoveWithTheProductCode(string uninstallString)
    {
        var program = ProgramRulesTests.Program(uninstall: uninstallString, key: "Something");

        var command = program.Uninstaller;

        Assert.NotNull(command);
        Assert.True(command.IsWindowsInstaller);
        Assert.Equal("msiexec.exe", command.Program);
        Assert.Equal("/x " + Code, command.Arguments);
    }

    [Fact]
    public void Msi_TakesTheProductCodeFromTheKeyName()
    {
        var program = ProgramRulesTests.Program(uninstall: string.Empty, key: Code.ToLowerInvariant(), msi: true);

        Assert.Equal("/x " + Code, program.Uninstaller!.Arguments);
    }

    [Fact]
    public void Msi_WithoutAProductCode_HasNoUninstaller() =>
        Assert.Null(ProgramRulesTests.Program(uninstall: "MsiExec.exe /I", key: "Tool", msi: true).Uninstaller);

    [Fact]
    public void Resolve_KeepsFullPathsAndFindsBareNamesOnlyInTheSystemFolder()
    {
        var system = Path.Combine(Path.GetTempPath(), "System32");

        Assert.Equal(Path.Combine(system, "msiexec.exe"), new UninstallCommand("msiexec.exe", "/x", true).Resolve(system));
        Assert.Equal(string.Empty, new UninstallCommand(@"Tool\uninstall.exe", string.Empty, false).Resolve(system));
        var full = Path.Combine(Path.GetTempPath(), "Tool", "uninstall.exe");
        Assert.Equal(full, new UninstallCommand(full, string.Empty, false).Resolve(system));
    }
}
