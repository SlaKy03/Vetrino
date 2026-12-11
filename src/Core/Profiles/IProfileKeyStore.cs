namespace Vetrino.Core.Profiles;

/// <summary>One entry of Windows' profile list: its name (the account identifier, with <c>.bak</c> for a leftover), folder and state.</summary>
public sealed record ProfileKey(string Name, string Path, int? State);

/// <summary>
/// The entries of Windows' profile list and the few changes a profile repair makes to them. Every name is an account
/// identifier, with or without <c>.bak</c>; anything else is refused. Tests use their own.
/// </summary>
public interface IProfileKeyStore
{
    IReadOnlyList<ProfileKey> ReadKeys();

    /// <summary>Saves the entry as a .reg file, so the repair can be undone by hand. Throws on failure.</summary>
    void Export(string name, string regFile);

    /// <summary>Removes the entry. Throws on failure.</summary>
    void Delete(string name);

    /// <summary>Gives an entry its new name, with everything below it. The new name must not exist. Throws on failure.</summary>
    void Rename(string name, string newName);

    /// <summary>Sets the entry's State and RefCount to 0, as Windows has it for a profile that is not loaded.</summary>
    void ResetState(string name);
}

/// <summary>Used where there are no Windows profiles: nothing can be read or changed.</summary>
public sealed class UnavailableProfileKeyStore : IProfileKeyStore
{
    public IReadOnlyList<ProfileKey> ReadKeys() => [];

    public void Export(string name, string regFile) => throw new PlatformNotSupportedException();

    public void Delete(string name) => throw new PlatformNotSupportedException();

    public void Rename(string name, string newName) => throw new PlatformNotSupportedException();

    public void ResetState(string name) => throw new PlatformNotSupportedException();
}
