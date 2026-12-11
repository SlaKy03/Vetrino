namespace Vetrino.Core.Profiles;

/// <summary>A user profile as Windows registers it: the folder that holds a user's desktop, documents and settings.</summary>
/// <param name="Sid">The security identifier Windows uses for the account, for example <c>S-1-5-21-...-1001</c>.</param>
/// <param name="Account">The account name, or empty when Windows cannot translate the identifier (a deleted account).</param>
/// <param name="Path">The profile folder.</param>
/// <param name="SizeBytes">Size of the folder, or <c>null</c> when it was not measured.</param>
/// <param name="SizeComplete">False when the folder could not be read in full, so the size is a lower bound.</param>
/// <param name="LastUse">When the profile was last signed in or out, or <c>null</c> when Windows does not say.</param>
/// <param name="IsSignedIn">True while the user is signed in (the profile is loaded).</param>
/// <param name="IsCurrent">True for the user that runs Vetrino.</param>
/// <param name="FolderExists">False when the registered folder is no longer there.</param>
public sealed record UserProfile(
    string Sid,
    string Account,
    string Path,
    long? SizeBytes,
    bool SizeComplete,
    DateTime? LastUse,
    bool IsSignedIn,
    bool IsCurrent,
    bool FolderExists)
{
    /// <summary>Profiles of Windows itself (system, local service, network service): not a person's profile.</summary>
    public bool IsService => ProfileRules.IsServiceSid(Sid);

    /// <summary>Administrator, Guest, DefaultUser and the other accounts Windows makes itself: never deleted.</summary>
    public bool IsBuiltIn => ProfileRules.IsBuiltIn(Sid, Account, Path);

    /// <summary>A temporary profile Windows keeps after a failed sign-in (its identifier ends in <c>.bak</c>).</summary>
    public bool IsLeftover => ProfileRules.IsLeftoverSid(Sid);

    /// <summary>The name to show: the account, or the folder name when the account is unknown.</summary>
    public string DisplayName => Account.Length > 0
        ? Account
        : System.IO.Path.GetFileName(Path.TrimEnd('\\', '/')) is { Length: > 0 } folder ? folder : Sid;
}

/// <summary>The profiles that were read, and the parts that could not be read and why.</summary>
public sealed record ProfileList(IReadOnlyList<UserProfile> Profiles, IReadOnlyList<string> Problems)
{
    public static ProfileList Empty { get; } = new([], []);

    /// <summary>The profiles of people: service profiles are left out.</summary>
    public IReadOnlyList<UserProfile> Users => [.. Profiles.Where(p => !p.IsService)];

    /// <summary>The total size of the people's profiles that were measured.</summary>
    public long TotalBytes => Users.Sum(p => p.SizeBytes ?? 0);
}
