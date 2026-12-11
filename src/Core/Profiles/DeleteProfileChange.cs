using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Profiles;

/// <summary>
/// Deletes one user profile through Windows, so the folder and the registry entries go together. There is no
/// backup: a profile can be tens of gigabytes, and the confirmation says so. Before and again right before the
/// deletion the profile is read afresh, and it is refused when it belongs to the user running Vetrino, when the
/// user is signed in, when it is a profile of Windows itself, a built-in account (Administrator, Guest, DefaultUser...) or a leftover entry of a temporary profile, or when
/// its folder is not directly inside the profiles folder. After the deletion Windows is asked again, to be sure.
/// </summary>
public sealed class DeleteProfileChange : IIrreversibleChange
{
    private readonly UserProfile _profile;
    private readonly IProfileSource _source;
    private readonly IProfileRemover _remover;
    private readonly RepairEnvironment _environment;

    internal DeleteProfileChange(UserProfile profile, IProfileSource source, IProfileRemover remover, RepairEnvironment environment)
    {
        _profile = profile;
        _source = source;
        _remover = remover;
        _environment = environment;
    }

    public ChangeKind Kind => ChangeKind.DeleteProfile;

    public string Target => $"{_profile.DisplayName} ({_profile.Path})";

    public string Warning => Text.Get(TextKeys.ProfilesDeleteWarning);

    public ChangeCheck Check()
    {
        if (!_environment.IsWindows)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNotWindows));
        }

        // The identifier alone decides what is checked: a profile the caller made up is judged by what Windows says.
        if (ProfileRules.IsServiceSid(_profile.Sid))
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonService));
        }

        if (ProfileRules.IsLeftoverSid(_profile.Sid))
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonTemporary));
        }

        if (ProfileRules.IsBuiltIn(_profile.Sid, _profile.Account, _profile.Path))
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonBuiltIn));
        }

        if (!_environment.IsAdministrator)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNeedsAdmin));
        }

        var current = _source.Find(_profile.Sid);
        if (current is null)
        {
            return ChangeCheck.NotFound(Text.Get(TextKeys.ProfilesReasonGone));
        }

        if (current.IsCurrent)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonCurrent));
        }

        if (current.IsSignedIn)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonSignedIn));
        }

        // What Windows lists now decides, not the copy the caller holds.
        if (current.IsBuiltIn)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonBuiltIn));
        }

        return CheckFolder(current.Path);
    }

    private ChangeCheck CheckFolder(string path) => CheckFolder(path, _source.ProfilesDirectory);

    // The folder must be a direct child of the profiles folder: never the profiles folder itself, a drive, or a
    // path somewhere else that a damaged registry entry points to.
    internal static ChangeCheck CheckFolder(string path, string? profilesDirectory)
    {
        if (profilesDirectory is not { Length: > 0 } root)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonNoRoot));
        }

        var folder = path.Trim().TrimEnd('\\', '/');
        var parent = Path.GetDirectoryName(folder)?.TrimEnd('\\', '/');
        return parent is not null
            && Path.GetFileName(folder).Length > 0
            && string.Equals(parent, root.Trim().TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)
            ? ChangeCheck.Ready
            : ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonOutside));
    }

    public string? Apply()
    {
        _remover.Delete(_profile.Sid);
        if (_source.Find(_profile.Sid) is not null)
        {
            throw new InvalidOperationException(Text.Get(TextKeys.ProfilesStillListed));
        }

        return Text.Get(TextKeys.ProfilesDetailDeleted);
    }
}
