using Vetrino.Core.Localization;

namespace Vetrino.Core.Profiles;

/// <summary>Reads the user profiles. Windows and the tests each have their own source. Nothing here changes the PC.</summary>
public interface IProfileSource
{
    ProfileList ReadAll();
}

/// <summary>Used where there is nothing to read (not Windows).</summary>
public sealed class UnavailableProfileSource : IProfileSource
{
    public ProfileList ReadAll() => new([], [Text.Get(TextKeys.SafetyReasonNotWindows)]);
}
