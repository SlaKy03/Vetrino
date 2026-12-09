namespace Vetrino.Core.Repairs.Execution;

/// <summary>What a finished command left behind.</summary>
/// <param name="ExitCode">Exit code of the process.</param>
/// <param name="Output">Readable output, with progress lines reduced to the last one.</param>
public sealed record CommandResult(int ExitCode, string Output);

/// <summary>Runs an external program and waits for it. Replaced by a fake in tests.</summary>
public interface ICommandExecutor
{
    /// <summary>
    /// Runs the program and returns when it ends. <paramref name="onLine"/> receives every
    /// line of output as it appears, possibly from another thread.
    /// </summary>
    CommandResult Run(string programPath, string arguments, Action<string>? onLine);
}
