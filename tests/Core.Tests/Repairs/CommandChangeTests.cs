using Vetrino.Core.Repairs;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Tests.Repairs;

public sealed class CommandChangeTests : IDisposable
{
    private RepairFixture? _fixture;

    public void Dispose() => _fixture?.Dispose();

    private CommandChange Create(
        bool administrator = true,
        bool windows = true,
        FakeExecutor? executor = null,
        string program = "sfc.exe",
        int[]? successCodes = null,
        Action<string>? onOutput = null)
    {
        _fixture = new RepairFixture(administrator, windows, executor);
        return new CommandChange(new CommandSpec(program, "/scannow", successCodes), _fixture.Environment, _fixture.Executor, onOutput);
    }

    [Fact]
    public void Target_IsTheCommandAsTheUserReadsIt()
    {
        var change = Create();

        Assert.Equal("sfc.exe /scannow", change.Target);
        Assert.Equal(ChangeKind.RunCommand, change.Kind);
    }

    [Fact]
    public void Check_IsReadyWithAdministratorRights()
    {
        Assert.True(Create().Check().IsReady);
    }

    [Fact]
    public void Check_IsBlockedWithoutAdministratorRights()
    {
        var check = Create(administrator: false).Check();

        Assert.Equal(ChangeOutcome.Blocked, check.SkipOutcome);
        Assert.Contains("administrator", check.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Check_IsBlockedOutsideWindows()
    {
        Assert.Equal(ChangeOutcome.Blocked, Create(windows: false).Check().SkipOutcome);
    }

    [Fact]
    public void Check_NotFoundWhenTheToolIsMissing()
    {
        var check = Create(program: "missing.exe").Check();

        Assert.Equal(ChangeOutcome.NotFound, check.SkipOutcome);
        Assert.Contains("missing.exe", check.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_RunsTheToolFromTheSystemFolderAndReportsTheEnd()
    {
        var executor = new FakeExecutor { Lines = ["Beginning scan.", "No integrity violations."] };
        var change = Create(executor: executor);

        var detail = change.Apply();

        Assert.Equal(["sfc.exe /scannow"], executor.Calls);
        Assert.Contains("No integrity violations.", detail, StringComparison.Ordinal);
        Assert.Contains("0", detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_SendsTheOutputWhileTheToolRuns()
    {
        var seen = new List<string>();
        var change = Create(executor: new FakeExecutor { Lines = ["a", "b"] }, onOutput: seen.Add);

        change.Apply();

        Assert.Equal(["a", "b"], seen);
    }

    [Fact]
    public void Apply_FailsOnAnExitCodeThatIsNotSuccess()
    {
        var executor = new FakeExecutor { Lines = ["Could not repair."], Handler = _ => new CommandResult(1, "Could not repair.") };
        var change = Create(executor: executor);

        var error = Assert.Throws<InvalidOperationException>(change.Apply);

        Assert.Contains("exit code 1", error.Message, StringComparison.Ordinal);
        Assert.Contains("Could not repair.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_AcceptsTheExtraSuccessCodesOfTheCommand()
    {
        var executor = new FakeExecutor { Handler = _ => new CommandResult(2, "The service is not started.") };
        var change = Create(executor: executor, successCodes: [0, 2]);

        Assert.NotNull(change.Apply());
    }

    [Fact]
    public void Apply_ExplainsAToolThatCannotStart()
    {
        var executor = new FakeExecutor { Handler = _ => throw new System.ComponentModel.Win32Exception("Access is denied") };
        var change = Create(executor: executor);

        var error = Assert.Throws<InvalidOperationException>(change.Apply);

        Assert.Contains("could not be started", error.Message, StringComparison.Ordinal);
        Assert.Contains("Access is denied", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_SaysWhenThereWasNoOutput()
    {
        var change = Create();

        Assert.Contains("No output.", change.Apply(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Spec_AcceptsOnlyZeroByDefault(int code, bool expected)
    {
        Assert.Equal(expected, new CommandSpec("sfc.exe", "/scannow").IsSuccess(code));
    }
}
