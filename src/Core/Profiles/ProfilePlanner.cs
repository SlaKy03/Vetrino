using Vetrino.Core.Localization;
using Vetrino.Core.Profiles.Windows;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Profiles;

/// <summary>
/// Reads the user profiles and builds the plan that deletes some of them. Simulation, confirmation and the log are
/// done by <see cref="ActionRunner"/>. Only the profile is deleted, never the account: a domain account lives on
/// the domain controller and a local account is left alone.
/// </summary>
public sealed class ProfilePlanner
{
    private readonly IProfileSource _source;
    private readonly IProfileRemover _remover;
    private readonly RepairEnvironment _environment;
    private readonly TimeProvider _time;

    public ProfilePlanner(IProfileSource source, IProfileRemover remover, RepairEnvironment environment, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(remover);
        ArgumentNullException.ThrowIfNull(environment);

        _source = source;
        _remover = remover;
        _environment = environment;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>A planner for the running system.</summary>
    public static ProfilePlanner CreateDefault() => OperatingSystem.IsWindows()
        ? new ProfilePlanner(new WindowsProfileSource(new ProfileRegistryLayout()), new WindowsProfileRemover(), RepairEnvironment.FromSystem())
        : new ProfilePlanner(new UnavailableProfileSource(), new UnavailableProfileRemover(), RepairEnvironment.FromSystem());

    public bool IsAdministrator => _environment.IsAdministrator;

    public ProfileList Read() => _source.ReadAll();

    /// <summary>A plan that deletes the given profiles, in the order given.</summary>
    public ActionPlan PlanDelete(IEnumerable<UserProfile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        return new ActionPlan(
            Text.Get(TextKeys.ProfilesPlanTitle),
            profiles.Select(p => new DeleteProfileChange(p, _source, _remover, _environment)));
    }

    /// <summary>
    /// The profiles nobody has signed in to for <paramref name="days"/> days: the ones to offer for deletion.
    /// Profiles of Windows, built-in accounts, temporary entries, the current user, signed-in users and profiles with no known last
    /// use are never offered: not knowing when it was used is not a reason to delete it.
    /// </summary>
    public IReadOnlyList<UserProfile> FindUnused(ProfileList list, int days)
    {
        ArgumentNullException.ThrowIfNull(list);

        var limit = _time.GetLocalNow().DateTime.AddDays(-Math.Max(days, 1));
        return [.. list.Users.Where(p =>
            !p.IsLeftover && !p.IsBuiltIn && !p.IsCurrent && !p.IsSignedIn && p.LastUse is { } last && last < limit)];
    }
}
