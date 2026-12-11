using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Programs;

/// <summary>
/// Removes one program with its own uninstaller, as "Installed apps" does: the uninstaller shows its own
/// window and can still be cancelled there. Vetrino deletes nothing itself. Afterwards the program must be
/// gone from the list, otherwise the change is a failure, so a cancelled or half-finished uninstall is never
/// reported as done.
/// </summary>
public sealed class UninstallChange : IChange
{
    /// <summary>Exit codes of a finished uninstall: done, done with a restart needed (MSI 3010 and 1641).</summary>
    private static readonly int[] SuccessCodes = [0, 3010, 1641];

    private static readonly int[] RestartCodes = [3010, 1641];

    /// <summary>ERROR_INSTALL_USEREXIT: the user cancelled the MSI uninstall.</summary>
    private const int UserCancelled = 1602;

    private readonly IProgramSource _source;
    private readonly IUninstallerRunner _runner;
    private readonly RepairEnvironment _environment;

    internal UninstallChange(InstalledProgram program, IProgramSource source, IUninstallerRunner runner, RepairEnvironment environment)
    {
        Program = program;
        _source = source;
        _runner = runner;
        _environment = environment;
    }

    public InstalledProgram Program { get; }

    public ChangeKind Kind => ChangeKind.UninstallProgram;

    public string Target => string.IsNullOrWhiteSpace(Program.Version) ? Program.Name : $"{Program.Name} {Program.Version}";

    public ChangeCheck Check()
    {
        if (!_environment.IsWindows)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNotWindows));
        }

        if (Program.IsProtected)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProgramsReasonProtected));
        }

        if (Program.NoRemove)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProgramsReasonNoRemove));
        }

        if (Program.IsMachineWide && !_environment.IsAdministrator)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNeedsAdmin));
        }

        if (Program.Uninstaller is not { } command)
        {
            return ChangeCheck.Blocked(Text.Format(TextKeys.ProgramsReasonNoUninstaller, Program.UninstallString));
        }

        var path = command.Resolve(_environment.SystemDirectory);
        if (path.Length == 0 || !File.Exists(path))
        {
            return ChangeCheck.Blocked(Text.Format(TextKeys.ProgramsReasonUninstallerMissing, path.Length == 0 ? command.Program : path));
        }

        bool installed;
        try
        {
            installed = _source.IsInstalled(Program);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return ChangeCheck.Blocked(Text.Format(TextKeys.ProgramsReasonUnreadable, ex.Message));
        }

        return installed ? ChangeCheck.Ready : ChangeCheck.NotFound(Text.Get(TextKeys.ProgramsReasonGone));
    }

    public string? Apply()
    {
        var command = Program.Uninstaller ?? throw new InvalidOperationException(Program.Id);
        var code = _runner.Run(command.Resolve(_environment.SystemDirectory), command.Arguments, () => !_source.IsInstalled(Program));

        if (code == UserCancelled)
        {
            throw new InvalidOperationException(Text.Get(TextKeys.ProgramsCancelledByUser));
        }

        // The registry decides: an uninstaller that reports success but leaves the program is a failure,
        // one that reports an error after removing it is a success that shows the code.
        if (_source.IsInstalled(Program))
        {
            throw new InvalidOperationException(SuccessCodes.Contains(code)
                ? Text.Get(TextKeys.ProgramsStillInstalled)
                : Text.Format(TextKeys.ProgramsUninstallerFailed, code));
        }

        var detail = Text.Get(TextKeys.ProgramsDetailRemoved);
        if (RestartCodes.Contains(code))
        {
            return $"{detail} {Text.Get(TextKeys.RepairRestartNeeded)}";
        }

        return SuccessCodes.Contains(code) ? detail : $"{detail} {Text.Format(TextKeys.ProgramsUninstallerFailed, code)}";
    }
}
