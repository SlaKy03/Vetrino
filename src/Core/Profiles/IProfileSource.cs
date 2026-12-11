using Vetrino.Core.Localization;

namespace Vetrino.Core.Profiles;

/// <summary>Reads the user profiles. Windows and the tests each have their own source. Nothing here changes the PC.</summary>
public interface IProfileSource
{
    ProfileList ReadAll();

    /// <summary>One profile by its identifier, read afresh and without measuring its folder; <c>null</c> when it is not listed.</summary>
    UserProfile? Find(string sid) =>
        ReadAll().Profiles.FirstOrDefault(p => p.Sid.Equals(sid, StringComparison.OrdinalIgnoreCase));

    /// <summary>The folder that holds the profiles (usually <c>C:\Users</c>), or <c>null</c> when it is not known.</summary>
    string? ProfilesDirectory => null;
}

/// <summary>Used where there is nothing to read (not Windows).</summary>
public sealed class UnavailableProfileSource : IProfileSource
{
    public ProfileList ReadAll() => new([], [Text.Get(TextKeys.SafetyReasonNotWindows)]);
}
