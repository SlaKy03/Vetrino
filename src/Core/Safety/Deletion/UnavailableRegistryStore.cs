using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>Used where there is no Windows registry: every key is missing and nothing can change.</summary>
internal sealed class UnavailableRegistryStore : IRegistryStore
{
    public bool KeyExists(RegistryKeyPath key) => false;

    public void Export(RegistryKeyPath key, string regFile) =>
        throw new PlatformNotSupportedException("The registry is only available on Windows.");

    public void DeleteTree(RegistryKeyPath key) =>
        throw new PlatformNotSupportedException("The registry is only available on Windows.");
}
