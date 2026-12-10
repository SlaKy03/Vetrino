using Vetrino.Core.Localization;
using Vetrino.Core.Programs.Windows;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Programs;

/// <summary>
/// Reads the installed programs and builds the plan that removes one. Simulation, confirmation and the
/// log are done by <see cref="ActionRunner"/>.
/// </summary>
public sealed class ProgramPlanner
{
    private readonly IProgramSource _source;
    private readonly IUninstallerRunner _runner;
    private readonly RepairEnvironment _environment;

    public ProgramPlanner(IProgramSource source, IUninstallerRunner runner, RepairEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(environment);

        _source = source;
        _runner = runner;
        _environment = environment;
    }

    /// <summary>A planner for the running system.</summary>
    public static ProgramPlanner CreateDefault()
    {
        var environment = RepairEnvironment.FromSystem();
        return OperatingSystem.IsWindows()
            ? new ProgramPlanner(new WindowsProgramRegistry(new ProgramRegistryLayout()), new WindowsUninstallerRunner(), environment)
            : new ProgramPlanner(new UnavailableProgramSource(), new UnavailableUninstallerRunner(), environment);
    }

    public bool IsAdministrator => _environment.IsAdministrator;

    public ProgramList Read() => _source.ReadAll();

    /// <summary>A plan that removes one program. One at a time: every uninstaller has its own window and questions.</summary>
    public ActionPlan PlanUninstall(InstalledProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return new ActionPlan(
            Text.Format(TextKeys.ProgramsPlanUninstall, program.Name),
            [new UninstallChange(program, _source, _runner, _environment)]);
    }

    private sealed class UnavailableUninstallerRunner : IUninstallerRunner
    {
        public int Run(string programPath, string arguments) =>
            throw new PlatformNotSupportedException(Text.Get(TextKeys.SafetyReasonNotWindows));
    }
}
