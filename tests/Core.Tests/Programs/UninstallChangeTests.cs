using Vetrino.Core.Localization;
using Vetrino.Core.Programs;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;
using Vetrino.Core.Tests.Safety;

namespace Vetrino.Core.Tests.Programs;

/// <summary>Programs kept in memory, and an uninstaller that only records what it was asked to run.</summary>
internal sealed class FakePrograms : IProgramSource, IUninstallerRunner
{
    private readonly List<InstalledProgram> _programs = [];
    private readonly HashSet<string> _installed = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Runs { get; } = [];

    public List<string> Problems { get; } = [];

    /// <summary>Exit code of the next uninstaller.</summary>
    public int ExitCode { get; set; }

    /// <summary>When false, the uninstaller "ends" but leaves the program installed.</summary>
    public bool RemovesProgram { get; set; } = true;

    /// <summary>When true, the program is removed even though the exit code is an error.</summary>
    public bool RemovesOnError { get; set; }

    public Exception? ReadFailure { get; set; }

    public InstalledProgram Add(InstalledProgram program)
    {
        _programs.Add(program);
        _installed.Add(program.Id);
        return program;
    }

    public void Remove(InstalledProgram program) => _installed.Remove(program.Id);

    public ProgramList ReadAll() => new([.. _programs.Where(p => _installed.Contains(p.Id))], Problems);

    public bool IsInstalled(InstalledProgram program) =>
        ReadFailure is null ? _installed.Contains(program.Id) : throw ReadFailure;

    public int Run(string programPath, string arguments)
    {
        Runs.Add($"{programPath} {arguments}".Trim());
        if ((ExitCode is 0 or 3010 or 1641 && RemovesProgram) || RemovesOnError)
        {
            _installed.Clear();
        }

        return ExitCode;
    }

    /// <summary>What the uninstaller was told to ask while it waits, after it ran.</summary>
    public bool? GoneAfterRun { get; private set; }

    public int Run(string programPath, string arguments, Func<bool> isGone)
    {
        var code = Run(programPath, arguments);
        GoneAfterRun = isGone();
        return code;
    }
}

public sealed class UninstallChangeTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakePrograms _programs = new();
    private readonly MemoryActionLog _log = new();
    private readonly string _uninstaller;

    public UninstallChangeTests()
    {
        _uninstaller = _temp.CreateFile(@"Tool\uninstall.exe", "x");
        _temp.CreateFile(@"System32\msiexec.exe", "x");
    }

    public void Dispose() => _temp.Dispose();

    private InstalledProgram Tool(ProgramScope scope = ProgramScope.Machine, string? name = null, bool noRemove = false) =>
        _programs.Add(ProgramRulesTests.Program(name: name ?? "Tool", uninstall: $"\"{_uninstaller}\" /remove", scope: scope, noRemove: noRemove));

    private ProgramPlanner Planner(bool administrator = true, bool windows = true) =>
        new(_programs, _programs, new RepairEnvironment
        {
            IsWindows = windows,
            IsAdministrator = administrator,
            SystemDirectory = _temp.Combine("System32"),
        });

    private ChangeResult Run(InstalledProgram program, ExecutionMode mode = ExecutionMode.Apply, bool answer = true, ProgramPlanner? planner = null) =>
        Assert.Single(new ActionRunner(_log, new FakePrompt(answer)).Run((planner ?? Planner()).PlanUninstall(program), mode).Results);

    [Fact]
    public void Apply_RunsTheProgramsOwnUninstallerAndChecksItIsGone()
    {
        var tool = Tool();

        var result = Run(tool);

        Assert.Equal(ChangeOutcome.Applied, result.Outcome);
        Assert.Equal(ChangeKind.UninstallProgram, result.Kind);
        Assert.Equal("Tool 1.0", result.Target);
        Assert.Equal(Text.Get(TextKeys.ProgramsDetailRemoved), result.Detail);
        Assert.Equal([$"{_uninstaller} /remove"], _programs.Runs);
    }

    [Fact]
    public void Msi_RunsMsiexecFromTheSystemFolder()
    {
        var code = "{23170F69-40C1-2702-2409-000001000000}";
        var package = _programs.Add(ProgramRulesTests.Program(uninstall: "MsiExec.exe /I" + code, key: code, msi: true));

        Assert.Equal(ChangeOutcome.Applied, Run(package).Outcome);
        Assert.Equal([$"{_temp.Combine("System32", "msiexec.exe")} /x {code}"], _programs.Runs);
    }

    [Theory]
    [InlineData(3010)]
    [InlineData(1641)]
    public void ARestartCode_IsASuccessThatAsksForARestart(int code)
    {
        _programs.ExitCode = code;

        var result = Run(Tool());

        Assert.Equal(ChangeOutcome.Applied, result.Outcome);
        Assert.Contains(Text.Get(TextKeys.RepairRestartNeeded), result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Simulation_RunsNothing()
    {
        Assert.Equal(ChangeOutcome.Simulated, Run(Tool(), ExecutionMode.Simulate).Outcome);
        Assert.Empty(_programs.Runs);
    }

    [Fact]
    public void Declined_RunsNothing()
    {
        Assert.Equal(ChangeOutcome.Cancelled, Run(Tool(), answer: false).Outcome);
        Assert.Empty(_programs.Runs);
    }

    [Fact]
    public void CancelledInTheUninstaller_IsAFailureThatSaysSo()
    {
        _programs.ExitCode = 1602;

        var result = Run(Tool());

        Assert.Equal(ChangeOutcome.Failed, result.Outcome);
        Assert.Equal(Text.Get(TextKeys.ProgramsCancelledByUser), result.Detail);
    }

    [Fact]
    public void AnErrorCode_IsAFailureWithTheCode()
    {
        _programs.ExitCode = 5;

        var result = Run(Tool());

        Assert.Equal(ChangeOutcome.Failed, result.Outcome);
        Assert.Contains("5", result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void AnErrorCodeAfterTheProgramWasRemoved_IsASuccessThatShowsTheCode()
    {
        _programs.ExitCode = 5;
        _programs.RemovesOnError = true;

        var result = Run(Tool());

        Assert.Equal(ChangeOutcome.Applied, result.Outcome);
        Assert.Contains(Text.Format(TextKeys.ProgramsUninstallerFailed, 5), result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void AProgramStillInstalledAfterwards_IsNeverReportedAsRemoved()
    {
        _programs.RemovesProgram = false;

        var result = Run(Tool());

        Assert.Equal(ChangeOutcome.Failed, result.Outcome);
        Assert.Equal(Text.Get(TextKeys.ProgramsStillInstalled), result.Detail);
    }

    [Theory]
    [InlineData("Microsoft Edge")]
    [InlineData("Microsoft Edge WebView2 Runtime")]
    public void Protected_IsNeverRemoved(string name)
    {
        var result = Run(Tool(name: name));

        Assert.Equal(ChangeOutcome.Blocked, result.Outcome);
        Assert.Equal(Text.Get(TextKeys.ProgramsReasonProtected), result.Detail);
        Assert.Empty(_programs.Runs);
    }

    [Fact]
    public void NoRemove_IsRespected()
    {
        Assert.Equal(ChangeOutcome.Blocked, Run(Tool(noRemove: true)).Outcome);
        Assert.Empty(_programs.Runs);
    }

    [Theory]
    [InlineData(ProgramScope.Machine, ChangeOutcome.Blocked)]
    [InlineData(ProgramScope.Machine32, ChangeOutcome.Blocked)]
    [InlineData(ProgramScope.User, ChangeOutcome.Applied)]
    public void WithoutAdministratorRights_OnlyTheUsersOwnProgramsAreRemoved(ProgramScope scope, ChangeOutcome expected)
    {
        Assert.Equal(expected, Run(Tool(scope), planner: Planner(administrator: false)).Outcome);
    }

    [Fact]
    public void AMissingUninstaller_IsBlockedWithItsPath()
    {
        var tool = _programs.Add(ProgramRulesTests.Program(uninstall: _temp.Combine("Gone", "uninstall.exe")));

        var result = Run(tool);

        Assert.Equal(ChangeOutcome.Blocked, result.Outcome);
        Assert.Contains("Gone", result.Detail, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"C:\Tool\remove.bat")]
    [InlineData(@"Tool\uninstall.exe")]
    [InlineData("")]
    public void AnUninstallCommandThatCannotBeRunSafely_IsBlocked(string uninstall)
    {
        var tool = _programs.Add(ProgramRulesTests.Program(uninstall: uninstall));

        Assert.Equal(ChangeOutcome.Blocked, Run(tool).Outcome);
        Assert.Empty(_programs.Runs);
    }

    [Fact]
    public void AProgramAlreadyGone_IsNotFound()
    {
        var tool = Tool();
        _programs.Remove(tool);

        var result = Run(tool);

        Assert.Equal(ChangeOutcome.NotFound, result.Outcome);
        Assert.Empty(_programs.Runs);
    }

    [Fact]
    public void ARegistrationThatCannotBeRead_BlocksWithoutThrowing()
    {
        var tool = Tool();
        _programs.ReadFailure = new UnauthorizedAccessException("denied");

        var result = Run(tool, ExecutionMode.Simulate);

        Assert.Equal(ChangeOutcome.Blocked, result.Outcome);
        Assert.Contains("denied", result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void OutsideWindows_NothingRuns()
    {
        Assert.Equal(ChangeOutcome.Blocked, Run(Tool(), planner: Planner(windows: false)).Outcome);
        Assert.Empty(_programs.Runs);
    }

    [Fact]
    public void TheUninstall_IsWrittenToTheLog()
    {
        Run(Tool());

        var entry = Assert.Single(_log.Entries);
        Assert.Equal(ChangeKind.UninstallProgram, entry.Kind);
        Assert.Equal(ChangeOutcome.Applied, entry.Outcome);
        Assert.Equal(Text.Format(TextKeys.ProgramsPlanUninstall, "Tool"), entry.Action);
    }

    [Fact]
    public void TheUninstallerIsToldWhenTheProgramIsGone()
    {
        Run(Tool());

        Assert.True(_programs.GoneAfterRun);
    }
}
