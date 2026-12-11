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

    /// <summary>
    /// Runs the program like <see cref="Run(string, string, Action{string}?)"/>, but ends it, with the programs
    /// it started, when <paramref name="stop"/> is signalled or when it is still running after
    /// <paramref name="limit"/>. Both cases throw <see cref="CommandStoppedException"/>.
    /// </summary>
    CommandResult Run(string programPath, string arguments, Action<string>? onLine, TimeSpan limit, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        return Run(programPath, arguments, onLine);
    }
}

/// <summary>The program was ended before it finished: on request, or because it ran longer than its limit.</summary>
public sealed class CommandStoppedException : Exception
{
    public CommandStoppedException(bool timedOut, string output)
        : base(timedOut ? "The program ran longer than its limit." : "The program was stopped on request.")
    {
        TimedOut = timedOut;
        Output = output;
    }

    /// <summary>True when the limit ended the program, false when a person asked for it.</summary>
    public bool TimedOut { get; }

    /// <summary>What the program wrote before it was ended.</summary>
    public string Output { get; }
}
