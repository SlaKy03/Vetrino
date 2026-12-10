using Vetrino.Core.Programs;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Logging;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Cli.Tests;

public sealed class ProgramsCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoCliPrograms", Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly SafetyServices _services;
    private readonly MemoryPrograms _programs = new();

    public ProgramsCommandTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Tool"));
        var uninstaller = Path.Combine(_root, "Tool", "uninstall.exe");
        File.WriteAllText(uninstaller, "x");
        _services = SafetyServices.Create(Path.Combine(_root, "Data"), new PathEnvironment { WindowsDirectory = Path.Combine(_root, "Windows") }, new NoRegistry());

        _programs.Add(new InstalledProgram("HKLM:Tool", ProgramScope.Machine, "Tool", "Tool", "2.1", "Vendor", new DateOnly(2026, 12, 1), string.Empty, 122880, $"\"{uninstaller}\" /x", false, false));
        _programs.Add(new InstalledProgram("HKCU:Chat", ProgramScope.User, "Chat", "Chat", string.Empty, string.Empty, null, string.Empty, null, $"\"{uninstaller}\"", false, false));
        _programs.Add(new InstalledProgram("HKLM:Edge", ProgramScope.Machine, "Edge", "Microsoft Edge WebView2 Runtime", "140.0", "Microsoft", null, string.Empty, null, $"\"{uninstaller}\"", false, false));
        _programs.Add(new InstalledProgram("HKLM:VC", ProgramScope.Machine, "VC", "Microsoft Visual C++ 2015-2022 Redistributable (x64)", "14.40", "Microsoft", null, string.Empty, null, $"\"{uninstaller}\"", false, false));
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

    private int Run(string typed, bool administrator, params string[] args) =>
        CommandRunner.Run(
            ["programs", .. args],
            new StringReader(typed + Environment.NewLine),
            _output,
            _error,
            () => _services,
            programPlanner: () => new ProgramPlanner(
                _programs,
                _programs,
                new RepairEnvironment { IsWindows = true, IsAdministrator = administrator },
                new LeftoverRoots([Path.Combine(_root, "Programs")])));

    [Fact]
    public void WithoutAVerb_ListsEveryProgramWithItsIdAndNotes()
    {
        Assert.Equal(CommandRunner.Success, Run(string.Empty, true));

        var text = _output.ToString();
        Assert.Contains("Installed programs (4)", text, StringComparison.Ordinal);
        Assert.Contains("Tool  2.1", text, StringComparison.Ordinal);
        Assert.Contains("id: HKLM:Tool", text, StringComparison.Ordinal);
        Assert.Contains("id: HKCU:Chat", text, StringComparison.Ordinal);
        Assert.Contains("120 MB", text, StringComparison.Ordinal);
        Assert.Contains("never removed", text, StringComparison.Ordinal);
        Assert.Contains("Other programs may need it", text, StringComparison.Ordinal);
        Assert.Contains("programs uninstall", text, StringComparison.Ordinal);
        Assert.DoesNotContain("administrator", text, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_programs.Runs);
    }

    [Fact]
    public void WithoutAdministratorRights_TheListSaysSo()
    {
        Run(string.Empty, false);

        Assert.Contains("administrator", _output.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Uninstall_WithoutApply_OnlyShowsThePlan()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "uninstall", "HKLM:Tool"));

        Assert.Contains("Uninstall program: Tool 2.1", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("--apply", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_programs.Runs);
    }

    [Fact]
    public void Uninstall_WithApplyAndYes_RunsTheUninstallerAndLogsIt()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "uninstall", "hklm:tool", "--apply"));

        Assert.Single(_programs.Runs);
        Assert.EndsWith("uninstall.exe /x", _programs.Runs[0], StringComparison.Ordinal);
        Assert.Contains("Done: 1", _output.ToString(), StringComparison.Ordinal);
        var entry = Assert.Single(JsonLinesActionLog.ReadFile(_services.Log.FileFor(DateTimeOffset.Now)));
        Assert.Equal(ChangeKind.UninstallProgram, entry.Kind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no")]
    public void Uninstall_WithoutTheFullWord_RunsNothing(string typed)
    {
        Run(typed, true, "uninstall", "HKLM:Tool", "--apply");

        Assert.Empty(_programs.Runs);
        Assert.Contains("Cancelled", _output.ToString(), StringComparison.Ordinal);
    }

    private string AddProgramWithFolder()
    {
        var folder = Path.Combine(_root, "Programs", "Left");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "data.txt"), "x");
        var uninstaller = Path.Combine(_root, "Tool", "uninstall.exe");
        _programs.Add(new InstalledProgram("HKCU:Left", ProgramScope.User, "Left", "Left", "1.0", string.Empty, null, folder, null, $"\"{uninstaller}\"", false, false));
        return folder;
    }

    [Fact]
    public void AfterARemoval_TheLeftoverFolderIsOfferedAndDeletedWithABackup()
    {
        var folder = AddProgramWithFolder();

        Assert.Equal(CommandRunner.Success, Run("yes" + Environment.NewLine + "yes", true, "uninstall", "HKCU:Left", "--apply"));

        Assert.False(Directory.Exists(folder));
        var text = _output.ToString();
        Assert.Contains("left this folder behind", text, StringComparison.Ordinal);
        Assert.Contains("Remove what Left left behind", text, StringComparison.Ordinal);
        Assert.Equal(2, JsonLinesActionLog.ReadFile(_services.Log.FileFor(DateTimeOffset.Now)).Count);
    }

    [Fact]
    public void DecliningTheLeftovers_KeepsTheFolder()
    {
        var folder = AddProgramWithFolder();

        Run("yes" + Environment.NewLine + "no", true, "uninstall", "HKCU:Left", "--apply");

        Assert.True(Directory.Exists(folder));
        Assert.Single(_programs.Runs);
    }

    [Fact]
    public void ASimulation_NeverTouchesTheFolder()
    {
        var folder = AddProgramWithFolder();

        Run("yes" + Environment.NewLine + "yes", true, "uninstall", "HKCU:Left");

        Assert.True(Directory.Exists(folder));
        Assert.DoesNotContain("left this folder behind", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void WhenTheUninstallFails_NoLeftoversAreOffered()
    {
        var folder = AddProgramWithFolder();
        _programs.RemovesProgram = false;

        Run("yes" + Environment.NewLine + "yes", true, "uninstall", "HKCU:Left", "--apply");

        Assert.True(Directory.Exists(folder));
        Assert.DoesNotContain("left this folder behind", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void AProtectedProgram_IsSkippedWithItsReason()
    {
        Run("yes", true, "uninstall", "HKLM:Edge", "--apply");

        Assert.Empty(_programs.Runs);
        Assert.Contains("never removes it", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutAdministratorRights_OnlyTheUsersOwnProgramRuns()
    {
        Run("yes", false, "uninstall", "HKLM:Tool", "--apply");
        Assert.Empty(_programs.Runs);

        Run("yes", false, "uninstall", "HKCU:Chat", "--apply");
        Assert.Single(_programs.Runs);
    }

    [Fact]
    public void AnUninstallerThatLeavesTheProgram_MakesTheExitCodeAFailure()
    {
        _programs.RemovesProgram = false;

        Assert.Equal(CommandRunner.Failure, Run("yes", true, "uninstall", "HKLM:Tool", "--apply"));

        Assert.Contains("still installed", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownId_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run("yes", true, "uninstall", "HKLM:Typo", "--apply"));

        Assert.Contains("HKLM:Typo", _error.ToString(), StringComparison.Ordinal);
        Assert.Empty(_programs.Runs);
    }

    [Fact]
    public void TwoPrograms_AreRefused()
    {
        Assert.Equal(CommandRunner.UsageError, Run("yes", true, "uninstall", "HKLM:Tool", "HKCU:Chat", "--apply"));

        Assert.Empty(_programs.Runs);
    }

    [Theory]
    [InlineData("uninstall")]
    [InlineData("remove", "HKLM:Tool")]
    [InlineData("uninstall", "HKLM:Tool", "--quiet")]
    [InlineData("--apply")]
    public void UsageMistakes_AreUsageErrors(params string[] args)
    {
        Assert.Equal(CommandRunner.UsageError, Run("yes", true, args));

        Assert.Empty(_programs.Runs);
    }

    [Fact]
    public void Usage_MentionsTheProgramsCommand()
    {
        CommandRunner.Run(["help"], TextReader.Null, _output, _error);

        Assert.Contains("programs [uninstall", _output.ToString(), StringComparison.Ordinal);
    }

    private sealed class MemoryPrograms : IProgramSource, IUninstallerRunner
    {
        private readonly List<InstalledProgram> _programs = [];
        private readonly HashSet<string> _installed = new(StringComparer.OrdinalIgnoreCase);
        private string? _running;

        public List<string> Runs { get; } = [];

        public bool RemovesProgram { get; set; } = true;

        public void Add(InstalledProgram program)
        {
            _programs.Add(program);
            _installed.Add(program.Id);
        }

        public ProgramList ReadAll() => new([.. _programs.Where(p => _installed.Contains(p.Id))], []);

        public bool IsInstalled(InstalledProgram program)
        {
            _running = program.Id;
            return _installed.Contains(program.Id);
        }

        public int Run(string programPath, string arguments)
        {
            Runs.Add($"{programPath} {arguments}".Trim());
            if (RemovesProgram && _running is not null)
            {
                _installed.Remove(_running);
            }

            return 0;
        }
    }

    private sealed class NoRegistry : IRegistryStore
    {
        public bool KeyExists(RegistryKeyPath key) => false;

        public void Export(RegistryKeyPath key, string regFile) => throw new NotSupportedException();

        public void DeleteTree(RegistryKeyPath key) => throw new NotSupportedException();
    }
}
