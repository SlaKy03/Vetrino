using Vetrino.Core.Localization;

namespace Vetrino.Core.Profiles;

/// <summary>Reads the user profiles. Windows and the tests each have their own source. Nothing here changes the PC.</summary>
public interface IProfileSource
{
    ProfileList ReadAll();

    /// <summary>
    /// The same list, read the way <paramref name="options"/> ask: gently for a read nobody waits for, and stopped
    /// early when its token is cancelled (then <see cref="OperationCanceledException"/> is thrown). A source with
    /// nothing slow to read can ignore the options.
    /// </summary>
    ProfileList ReadAll(ProfileReadOptions options) => ReadAll();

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
