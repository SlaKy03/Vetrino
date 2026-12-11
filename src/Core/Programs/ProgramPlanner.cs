using Vetrino.Core.Localization;
using Vetrino.Core.Programs.Windows;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;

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
    private readonly LeftoverRoots _roots;
    private readonly Func<FolderUse> _use;

    public ProgramPlanner(
        IProgramSource source,
        IUninstallerRunner runner,
        RepairEnvironment environment,
        LeftoverRoots? roots = null,
        Func<FolderUse>? use = null)
    {
        _use = use ?? (() => FolderUse.None);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(environment);

        _source = source;
        _runner = runner;
        _environment = environment;
        _roots = roots ?? LeftoverRoots.None;
    }

    /// <summary>A planner for the running system.</summary>
    public static ProgramPlanner CreateDefault()
    {
        var environment = RepairEnvironment.FromSystem();
        return OperatingSystem.IsWindows()
            ? new ProgramPlanner(new WindowsProgramRegistry(new ProgramRegistryLayout()), new WindowsUninstallerRunner(), environment, LeftoverRoots.FromSystem(), WindowsFolderUse.Read)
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

    /// <summary>
    /// The folders a program that was just uninstalled left behind: its own install folder, when it is a
    /// program folder that no other installed program, running program, service or startup item uses.
    /// Empty when there is nothing to clean.
    /// </summary>
    public IReadOnlyList<string> FindLeftovers(InstalledProgram removed) =>
        ProgramLeftovers.Find(removed, _source.ReadAll().Programs, _roots, Directory.Exists, _use());

    /// <summary>A plan that deletes the leftovers through the safe deleter: protected paths are refused and a backup is saved first.</summary>
    public ActionPlan PlanLeftovers(InstalledProgram removed, IEnumerable<string> folders, SafeDeleter deleter)
    {
        ArgumentNullException.ThrowIfNull(removed);
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(deleter);
        return deleter.Plan(Text.Format(TextKeys.ProgramsPlanLeftovers, removed.Name), folders);
    }

    private sealed class UnavailableUninstallerRunner : IUninstallerRunner
    {
        public int Run(string programPath, string arguments) =>
            throw new PlatformNotSupportedException(Text.Get(TextKeys.SafetyReasonNotWindows));
    }
}
