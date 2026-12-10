namespace Vetrino.Core.Repairs;

/// <summary>
/// A Windows tool and its arguments. Both are fixed text written in the code, never
/// built from user input. The program is looked up in the Windows system folder only.
/// </summary>
/// <param name="Program">File name of the tool, for example <c>sfc.exe</c>.</param>
/// <param name="Arguments">Command line arguments, for example <c>/scannow</c>.</param>
/// <param name="SuccessCodes">Exit codes that mean success. Default: only 0.</param>
public sealed record CommandSpec(string Program, string Arguments, IReadOnlyList<int>? SuccessCodes = null)
{
    /// <summary>
    /// ERROR_SUCCESS_REBOOT_REQUIRED: the work is done, but Windows must restart to finish it.
    /// DISM uses it; it is a success only for the tools that list it.
    /// </summary>
    public const int RestartRequired = 3010;

    /// <summary>The command as the user reads it, for the confirmation list and the log.</summary>
    public string DisplayText => $"{Program} {Arguments}".Trim();

    public bool IsSuccess(int exitCode) => (SuccessCodes ?? [0]).Contains(exitCode);
}
