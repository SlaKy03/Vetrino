using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Startup.Windows;

namespace Vetrino.Core.Startup;

/// <summary>
/// Reads the startup items and builds the plans that turn them off or on. A plan only lists changes:
/// simulation, confirmation and the log are done by <see cref="ActionRunner"/>.
/// </summary>
public sealed class StartupPlanner
{
    private readonly IStartupStore _store;
    private readonly RepairEnvironment _environment;

    public StartupPlanner(IStartupStore store, RepairEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(environment);

        _store = store;
        _environment = environment;
    }

    /// <summary>A planner for the running system.</summary>
    public static StartupPlanner CreateDefault()
    {
        IStartupStore store = OperatingSystem.IsWindows() ? new WindowsStartupStore() : new UnavailableStartupStore();
        return new StartupPlanner(store, RepairEnvironment.FromSystem());
    }

    public bool IsAdministrator => _environment.IsAdministrator;

    public StartupList Read() => _store.ReadAll();

    /// <summary>A plan that turns the given items off (<paramref name="enable"/> false) or back on.</summary>
    public ActionPlan Plan(IEnumerable<StartupEntry> entries, bool enable)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var title = Text.Get(enable ? TextKeys.StartupPlanEnable : TextKeys.StartupPlanDisable);
        return new ActionPlan(title, entries.Select(e => new StartupChange(e, enable, _store, _environment)));
    }
}
