using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>The registry operations that safe deletion needs. Replaced by a fake in tests.</summary>
public interface IRegistryStore
{
    bool KeyExists(RegistryKeyPath key);

    /// <summary>Saves the key and all its subkeys and values as a .reg file. Throws on failure.</summary>
    void Export(RegistryKeyPath key, string regFile);

    /// <summary>Deletes the key with all its subkeys. Throws on failure.</summary>
    void DeleteTree(RegistryKeyPath key);
}
