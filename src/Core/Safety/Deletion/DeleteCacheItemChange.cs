using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>
/// Deletes one item of a cache that Windows fills again by itself, without a backup: a zip of files that are
/// downloaded again would take almost the space it frees. Only items directly inside one of the
/// <see cref="Caches"/> of the Windows folder are accepted, and the protected paths are still checked.
/// </summary>
public sealed class DeleteCacheItemChange : IChange
{
    /// <summary>The only caches whose content may be deleted without a backup.</summary>
    internal static readonly string[] Caches = [@"SoftwareDistribution\Download"];

    private readonly ProtectedPaths _protection;
    private readonly string _cacheFolder;

    internal DeleteCacheItemChange(string path, string cacheFolder, ProtectedPaths protection)
    {
        _protection = protection;
        _cacheFolder = PathRules.TryCanonical(cacheFolder) ?? cacheFolder;
        _protection.Check(path, out var canonical);
        Target = canonical ?? path;
        Kind = Directory.Exists(Target) ? ChangeKind.DeleteFolder : ChangeKind.DeleteFile;
    }

    public ChangeKind Kind { get; }

    public string Target { get; }

    public ChangeCheck Check()
    {
        // The cache of the real Windows folder only: a folder elsewhere with the same name is not Windows' cache.
        var isCache = _protection.WindowsDirectory is { } windows
            && Caches.Any(c => _cacheFolder.Equals(Path.Combine(windows, c), StringComparison.OrdinalIgnoreCase));
        if (!isCache || !string.Equals(Path.GetDirectoryName(Target), _cacheFolder, StringComparison.OrdinalIgnoreCase))
        {
            return ChangeCheck.Blocked(Text.Format(TextKeys.CleanupReasonNotCache, _cacheFolder));
        }

        var verdict = _protection.Check(Target, out _);
        if (!verdict.IsAllowed)
        {
            return ChangeCheck.Blocked(verdict.Reason!);
        }

        if (DeletePathChange.LocationProblem(Target) is { } problem)
        {
            return ChangeCheck.Blocked(problem);
        }

        return File.Exists(Target) || Directory.Exists(Target)
            ? ChangeCheck.Ready
            : ChangeCheck.NotFound(Text.Get(TextKeys.SafetyReasonNotFound));
    }

    public string? Apply()
    {
        FileSystemInfo item = Directory.Exists(Target) ? new DirectoryInfo(Target) : new FileInfo(Target);
        var freed = FileSystemOperations.DeleteWithoutBackup(item);
        return Text.Format(TextKeys.CleanupDetailNoBackup, ByteSize.Format(freed, System.Globalization.CultureInfo.CurrentCulture));
    }
}
