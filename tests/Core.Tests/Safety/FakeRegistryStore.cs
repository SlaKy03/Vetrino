using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Tests.Safety;

/// <summary>An in-memory registry: a set of key paths.</summary>
internal sealed class FakeRegistryStore : IRegistryStore
{
    public HashSet<string> Keys { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool FailExport { get; set; }

    public List<string> Exported { get; } = [];

    public bool KeyExists(RegistryKeyPath key) => Keys.Contains(key.ToString());

    public void Export(RegistryKeyPath key, string regFile)
    {
        if (FailExport)
        {
            throw new IOException("export failed");
        }

        File.WriteAllText(regFile, $"Windows Registry Editor Version 5.00\r\n\r\n[{key}]\r\n");
        Exported.Add(key.ToString());
    }

    public void DeleteTree(RegistryKeyPath key)
    {
        var name = key.ToString();
        Keys.RemoveWhere(k => k.Equals(name, StringComparison.OrdinalIgnoreCase)
            || k.StartsWith(name + "\\", StringComparison.OrdinalIgnoreCase));
    }
}
