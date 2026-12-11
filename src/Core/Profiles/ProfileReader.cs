using Vetrino.Core.Profiles.Windows;
using Vetrino.Core.Repairs;

namespace Vetrino.Core.Profiles;

/// <summary>Reads the user profiles of the PC. Read-only: no profile is changed or deleted.</summary>
public sealed class ProfileReader(IProfileSource source, RepairEnvironment environment)
{
    /// <summary>A reader for the running system.</summary>
    public static ProfileReader CreateDefault() => new(
        OperatingSystem.IsWindows() ? new WindowsProfileSource(new ProfileRegistryLayout()) : new UnavailableProfileSource(),
        RepairEnvironment.FromSystem());

    /// <summary>Without administrator rights the folders of other users cannot be opened, so their sizes are incomplete.</summary>
    public bool IsAdministrator => environment.IsAdministrator;

    public ProfileList Read() => source.ReadAll();
}
