using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>
/// The single place where Vetrino deletes files, folders and registry keys.
/// It only builds changes: they still have to be run by <see cref="ActionRunner"/>,
/// which simulates, asks for confirmation and logs. Every change is checked
/// against the protected paths and keys and is backed up before it runs.
/// </summary>
public sealed class SafeDeleter
{
    private readonly ProtectedPaths _paths;
    private readonly ProtectedRegistryKeys _keys;
    private readonly IRegistryStore _registry;
    private readonly BackupStore _backups;

    public SafeDeleter(ProtectedPaths paths, ProtectedRegistryKeys keys, IRegistryStore registry, BackupStore backups)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(backups);

        _paths = paths;
        _keys = keys;
        _registry = registry;
        _backups = backups;
    }

    /// <summary>Deletion of a file or folder, with a zip backup.</summary>
    public IChange DeletePath(string path) => new DeletePathChange(path, _paths, _backups);

    /// <summary>
    /// Deletion of an item directly inside a cache that Windows fills again by itself (the Windows Update downloads),
    /// without a backup. Anything outside the known caches is refused when it is checked.
    /// </summary>
    public IChange DeleteCacheItem(string path, string cacheFolder) => new DeleteCacheItemChange(path, cacheFolder, _paths);

    /// <summary>
    /// Deletion of an entry directly inside a Temp folder that nothing has created or changed since
    /// <paramref name="cutoffUtc"/>, without a backup. Anything else is refused when it is checked.
    /// </summary>
    public IChange DeleteOldTempItem(string path, string tempFolder, DateTime cutoffUtc) =>
        new DeleteOldTempItemChange(path, tempFolder, cutoffUtc, _paths);

    /// <summary>
    /// Puts back a file or folder deleted with a backup: <paramref name="zipPath"/> must be a zip among Vetrino's
    /// backups, and nothing may be at <paramref name="target"/>. Nothing is overwritten.
    /// </summary>
    public IChange Restore(string zipPath, string target) => new RestoreBackupChange(zipPath, target, _paths, _backups);

    /// <summary>Deletion of a registry key and its subkeys, with a .reg backup.</summary>
    public IChange DeleteRegistryKey(string key) => new DeleteRegistryKeyChange(key, _keys, _registry, _backups);

    /// <summary>Picks file or registry deletion from the text: keys start with a hive name such as HKCU.</summary>
    public IChange Delete(string target) =>
        RegistryKeyPath.LooksLikeKey(target) ? DeleteRegistryKey(target) : DeletePath(target);

    /// <summary>A plan that deletes all the given targets.</summary>
    public ActionPlan Plan(string title, IEnumerable<string> targets) =>
        new(title, targets.Select(Delete));
}
