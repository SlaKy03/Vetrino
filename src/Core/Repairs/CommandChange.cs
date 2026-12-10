using System.ComponentModel;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs.Execution;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Repairs;

/// <summary>
/// Runs one Windows tool, for example <c>sfc.exe /scannow</c>. It runs only on Windows, only with
/// administrator rights and only a tool found in the Windows system folder.
/// </summary>
public sealed class CommandChange : IChange
{
    private readonly CommandSpec _spec;
    private readonly RepairEnvironment _environment;
    private readonly ICommandExecutor _executor;
    private readonly Action<string>? _onOutput;

    internal CommandChange(CommandSpec spec, RepairEnvironment environment, ICommandExecutor executor, Action<string>? onOutput)
    {
        _spec = spec;
        _environment = environment;
        _executor = executor;
        _onOutput = onOutput;
    }

    public ChangeKind Kind => ChangeKind.RunCommand;

    public string Target => _spec.DisplayText;

    private string ProgramPath => Path.Combine(_environment.SystemDirectory, _spec.Program);

    public ChangeCheck Check()
    {
        if (!_environment.IsWindows)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNotWindows));
        }

        if (!_environment.IsAdministrator)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNeedsAdmin));
        }

        return File.Exists(ProgramPath)
            ? ChangeCheck.Ready
            : ChangeCheck.NotFound(Text.Format(TextKeys.SafetyReasonProgramMissing, _spec.Program));
    }

    public string? Apply()
    {
        CommandResult result;
        try
        {
            result = _executor.Run(ProgramPath, _spec.Arguments, _onOutput);
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            throw new InvalidOperationException(Text.Format(TextKeys.RepairCommandNotStarted, ex.Message), ex);
        }

        var summary = OutputText.Summarize(result.Output);
        if (summary.Length == 0)
        {
            summary = Text.Get(TextKeys.RepairCommandNoOutput);
        }

        if (!_spec.IsSuccess(result.ExitCode))
        {
            throw new InvalidOperationException(Text.Format(TextKeys.RepairCommandFailed, result.ExitCode, summary));
        }

        var done = Text.Format(TextKeys.RepairCommandSucceeded, result.ExitCode, summary);
        return result.ExitCode == CommandSpec.RestartRequired ? $"{done} {Text.Get(TextKeys.RepairCommandRestartNeeded)}" : done;
    }
}
