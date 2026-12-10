using Vetrino.Core.Localization;

namespace Vetrino.Core.Programs;

/// <summary>Reads the installed programs. Windows and the tests each have their own source.</summary>
public interface IProgramSource
{
    /// <summary>Reads every program. A source that cannot be read is reported in <see cref="ProgramList.Problems"/>.</summary>
    ProgramList ReadAll();

    /// <summary>True while the program is still registered, so after an uninstall it tells whether it really went.</summary>
    bool IsInstalled(InstalledProgram program);
}

/// <summary>Used where there is nothing to read (not Windows).</summary>
public sealed class UnavailableProgramSource : IProgramSource
{
    public ProgramList ReadAll() => new([], [Text.Get(TextKeys.SafetyReasonNotWindows)]);

    public bool IsInstalled(InstalledProgram program) => false;
}
