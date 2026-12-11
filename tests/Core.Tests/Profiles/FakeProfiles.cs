using Vetrino.Core.Profiles;

namespace Vetrino.Core.Tests.Profiles;

/// <summary>Keeps profiles in memory: it is both the source and the remover, and records what it was asked to delete.</summary>
internal sealed class FakeProfiles : IProfileSource, IProfileRemover
{
    private readonly List<UserProfile> _profiles = [];

    public string? ProfilesDirectory { get; set; } = @"C:\Users";

    public List<string> Deleted { get; } = [];

    /// <summary>When true, the profile is still listed after Delete (Windows kept it).</summary>
    public bool KeepAfterDelete { get; set; }

    public string? FailWith { get; set; }

    public FakeProfiles Add(UserProfile profile)
    {
        _profiles.Add(profile);
        return this;
    }

    public ProfileList ReadAll() => new([.. _profiles], []);

    public void Delete(string sid)
    {
        if (FailWith is not null)
        {
            throw new IOException(FailWith);
        }

        Deleted.Add(sid);
        if (!KeepAfterDelete)
        {
            _profiles.RemoveAll(p => p.Sid.Equals(sid, StringComparison.OrdinalIgnoreCase));
        }
    }

    public static UserProfile Profile(
        string sid = "S-1-5-21-1-2-3-1001",
        string account = @"DOM\ada",
        string path = @"C:\Users\ada",
        long? size = 1000,
        DateTime? lastUse = null,
        bool signedIn = false,
        bool current = false) =>
        new(sid, account, path, size, true, lastUse, signedIn, current, true);
}
