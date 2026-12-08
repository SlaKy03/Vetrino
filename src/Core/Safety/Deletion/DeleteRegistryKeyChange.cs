using Vetrino.Core.Localization;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>
/// Deletes one registry key with its subkeys after checking the protected keys
/// and exporting a .reg backup. If the backup fails, nothing is deleted.
/// </summary>
public sealed class DeleteRegistryKeyChange : IChange
{
    private readonly ProtectedRegistryKeys _protection;
    private readonly IRegistryStore _registry;
    private readonly BackupStore _backups;
    private readonly RegistryKeyPath? _key;

    internal DeleteRegistryKeyChange(string key, ProtectedRegistryKeys protection, IRegistryStore registry, BackupStore backups)
    {
        _protection = protection;
        _registry = registry;
        _backups = backups;
        _protection.Check(key, out _key);
        Target = _key?.ToString() ?? key;
    }

    public ChangeKind Kind => ChangeKind.DeleteRegistryKey;

    public string Target { get; }

    public ChangeCheck Check()
    {
        var verdict = _protection.Check(Target, out _);
        if (!verdict.IsAllowed)
        {
            return ChangeCheck.Blocked(verdict.Reason!);
        }

        return _registry.KeyExists(_key!) ? ChangeCheck.Ready : ChangeCheck.NotFound(Text.Get(TextKeys.SafetyReasonNotFound));
    }

    public string? Apply()
    {
        var key = _key ?? throw new InvalidOperationException(Target);
        var label = key.Segments.Count > 0 ? key.Segments[^1] : key.HiveName;

        var regFile = _backups.NewFile(label, ".reg");
        _registry.Export(key, regFile);
        _registry.DeleteTree(key);

        return Text.Format(TextKeys.SafetyDetailBackup, regFile);
    }
}
