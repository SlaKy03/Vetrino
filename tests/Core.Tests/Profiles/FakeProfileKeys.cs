using Vetrino.Core.Profiles;

namespace Vetrino.Core.Tests.Profiles;

/// <summary>Keeps the entries of the profile list in memory and records what the repair does to them, in order.</summary>
internal sealed class FakeProfileKeys : IProfileKeyStore
{
    private readonly List<ProfileKey> _keys = [];

    public List<string> Calls { get; } = [];

    public List<string> Exported { get; } = [];

    /// <summary>When set, ResetState leaves State as it is (Windows did not keep the change).</summary>
    public bool IgnoreReset { get; set; }

    public FakeProfileKeys Add(string name, string path, int? state = null)
    {
        _keys.Add(new ProfileKey(name, path, state));
        return this;
    }

    public IReadOnlyList<ProfileKey> ReadKeys() => [.. _keys];

    public void Export(string name, string regFile)
    {
        Calls.Add("export " + name);
        File.WriteAllText(regFile, name);
        Exported.Add(regFile);
    }

    public void Delete(string name)
    {
        Calls.Add("delete " + name);
        _keys.RemoveAll(k => k.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    public void Rename(string name, string newName)
    {
        Calls.Add($"rename {name} {newName}");
        var index = _keys.FindIndex(k => k.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        _keys[index] = _keys[index] with { Name = newName };
    }

    public void ResetState(string name)
    {
        Calls.Add("reset " + name);
        if (IgnoreReset)
        {
            return;
        }

        var index = _keys.FindIndex(k => k.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        _keys[index] = _keys[index] with { State = 0 };
    }
}
