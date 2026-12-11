using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;

namespace Vetrino.Core.Profiles;

/// <summary>
/// Repairs a profile Windows could not load and replaced with a temporary one. Windows renames the real entry of its
/// profile list to <c>&lt;id&gt;.bak</c> and makes a new, temporary one; the steps are the ones Microsoft documents: the
/// temporary entry is removed, the <c>.bak</c> entry takes its name back and its State is set to 0. Both entries are
/// saved as .reg files first, so nothing is lost; no profile folder is touched. Refused while the user is signed in,
/// when the profile folder is gone, holds no settings file or is not directly inside the profiles folder, when the
/// account has another profile that is not a temporary one, and without administrator rights.
/// After the change the list is read again, to be sure the entry has its name back.
/// </summary>
public sealed class RepairProfileChange : IChange
{
    private readonly UserProfile _profile;
    private readonly IProfileSource _source;
    private readonly IProfileKeyStore _keys;
    private readonly BackupStore _backups;
    private readonly RepairEnvironment _environment;

    internal RepairProfileChange(UserProfile profile, IProfileSource source, IProfileKeyStore keys, BackupStore backups, RepairEnvironment environment)
    {
        _profile = profile;
        _source = source;
        _keys = keys;
        _backups = backups;
        _environment = environment;
    }

    public ChangeKind Kind => ChangeKind.RepairProfile;

    public string Target => $"{_profile.DisplayName} ({_profile.Path})";

    private string Bare => _profile.Sid.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) ? _profile.Sid[..^4] : _profile.Sid;

    public ChangeCheck Check()
    {
        if (!_environment.IsWindows)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNotWindows));
        }

        if (!ProfileRules.IsLeftoverSid(_profile.Sid))
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonNotLeftover));
        }

        if (!_environment.IsAdministrator)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNeedsAdmin));
        }

        var keys = _keys.ReadKeys();
        var backup = keys.FirstOrDefault(k => k.Name.Equals(_profile.Sid, StringComparison.OrdinalIgnoreCase));
        if (backup is null)
        {
            return ChangeCheck.NotFound(Text.Get(TextKeys.ProfilesReasonGone));
        }

        // The user must be out: a loaded profile cannot be put back, and its temporary entry is in use.
        if (_source.Find(Bare)?.IsSignedIn == true)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonSignedIn));
        }

        var folder = DeleteProfileChange.CheckFolder(backup.Path, _source.ProfilesDirectory);
        if (!folder.IsReady)
        {
            return folder;
        }

        if (!Directory.Exists(backup.Path))
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonNoFolder));
        }

        // Without the settings file Windows could not load this profile either, and the user would be back where they started.
        if (!File.Exists(Path.Combine(backup.Path, "NTUSER.DAT")))
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.ProfilesReasonNoSettings));
        }

        // The entry that is removed must be the temporary one. A .bak entry can be years old: when the account has a
        // working profile today, putting the old one back would take that profile away from the user.
        var current = keys.FirstOrDefault(k => k.Name.Equals(Bare, StringComparison.OrdinalIgnoreCase));
        return current is null || IsTemporary(current, backup, _source.ProfilesDirectory)
            ? ChangeCheck.Ready
            : ChangeCheck.Blocked(Text.Format(TextKeys.ProfilesReasonOtherProfile, current.Path));
    }

    /// <summary>
    /// True when the entry without <c>.bak</c> can be given up: its folder is gone (Windows deletes a temporary
    /// profile at sign-out), it is the same folder as the one being restored, or it is one of the folders Windows
    /// names TEMP (TEMP, TEMP.DOMAIN, TEMP.DOMAIN.000) directly inside the profiles folder.
    /// </summary>
    internal static bool IsTemporary(ProfileKey current, ProfileKey backup, string? profilesDirectory)
    {
        var folder = current.Path.Trim().TrimEnd('\\', '/');
        if (folder.Length == 0 || !Directory.Exists(folder))
        {
            return true;
        }

        if (string.Equals(folder, backup.Path.Trim().TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var name = Path.GetFileName(folder);
        var inProfiles = profilesDirectory is not null && string.Equals(
            Path.GetDirectoryName(folder)?.TrimEnd('\\', '/'),
            profilesDirectory.Trim().TrimEnd('\\', '/'),
            StringComparison.OrdinalIgnoreCase);
        return inProfiles
            && (name.Equals("TEMP", StringComparison.OrdinalIgnoreCase) || name.StartsWith("TEMP.", StringComparison.OrdinalIgnoreCase));
    }

    public string? Apply()
    {
        var keys = _keys.ReadKeys();
        var hasTemporary = keys.Any(k => k.Name.Equals(Bare, StringComparison.OrdinalIgnoreCase));
        var file = _backups.NewFile($"ProfileList-{Bare}-bak", ".reg");
        _keys.Export(_profile.Sid, file);
        if (hasTemporary)
        {
            _keys.Export(Bare, _backups.NewFile($"ProfileList-{Bare}", ".reg"));
            _keys.Delete(Bare);
        }

        _keys.Rename(_profile.Sid, Bare);
        _keys.ResetState(Bare);

        var after = _keys.ReadKeys();
        if (!after.Any(k => k.Name.Equals(Bare, StringComparison.OrdinalIgnoreCase) && k.State == 0)
            || after.Any(k => k.Name.Equals(_profile.Sid, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(Text.Format(TextKeys.ProfilesRepairNotKept, file));
        }

        return Text.Format(TextKeys.ProfilesRepairDetail, file);
    }
}
