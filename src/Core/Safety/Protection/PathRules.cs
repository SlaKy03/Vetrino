using Vetrino.Core.Localization;

namespace Vetrino.Core.Safety.Protection;

/// <summary>
/// Turns a path typed by a user or found on disk into one canonical, comparable
/// form, and refuses the forms that could hide what is really being deleted.
/// </summary>
public static class PathRules
{
    private static readonly char[] Forbidden = ['*', '?', '"', '<', '>', '|'];

    /// <summary>
    /// Returns the canonical full path, or null with a translated reason.
    /// Accepted: full local paths such as <c>C:\Folder\File.txt</c>.
    /// Refused: relative paths, network and device paths (<c>\\server</c>,
    /// <c>\\?\</c>), wildcards, alternate data streams, names ending in a dot or space
    /// and 8.3 short names that cannot be expanded (<c>C:\PROGRA~1</c> becomes
    /// <c>C:\Program Files</c> when it exists).
    /// </summary>
    public static string? Normalize(string? path, out string? reason)
    {
        reason = null;
        if (string.IsNullOrWhiteSpace(path)
            || path.IndexOfAny(Forbidden) >= 0
            || path.StartsWith(@"\\", StringComparison.Ordinal)
            || path.StartsWith("//", StringComparison.Ordinal)
            || !IsDriveQualified(path))
        {
            reason = Text.Format(TextKeys.SafetyReasonInvalidPath, path ?? string.Empty);
            return null;
        }

        string full;
        try
        {
            full = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            reason = Text.Format(TextKeys.SafetyReasonInvalidPath, path);
            return null;
        }

        // A colon after the drive letter means an alternate data stream.
        if (full.IndexOf(':', 2) >= 0)
        {
            reason = Text.Format(TextKeys.SafetyReasonInvalidPath, path);
            return null;
        }

        full = TrimEnd(full);

        // A drive made with "subst" is another name for a folder: S:\ may be C:\Windows. The folder's own name is used.
        if (OperatingSystem.IsWindows())
        {
            if (FollowSubst(full, NativeMethods.QueryDosDevice) is not { } real)
            {
                reason = Text.Format(TextKeys.SafetyReasonInvalidPath, path);
                return null;
            }

            full = real;
        }

        if (Segments(full).Any(IsShortName))
        {
            full = TrimEnd(ExpandShortNames(full));
        }

        // Windows ignores trailing dots and spaces in some places and not in others.
        if (Segments(full).Any(s => s.EndsWith('.') || s.EndsWith(' ')))
        {
            reason = Text.Format(TextKeys.SafetyReasonInvalidPath, path);
            return null;
        }

        if (Segments(full).Any(IsShortName))
        {
            reason = Text.Format(TextKeys.SafetyReasonShortName, path);
            return null;
        }

        return full;
    }

    /// <summary>True when <paramref name="path"/> is <paramref name="root"/> or inside it. Both must be canonical.</summary>
    public static bool IsSameOrInside(string path, string root) =>
        string.Equals(path, root, StringComparison.OrdinalIgnoreCase) || IsInside(path, root);

    /// <summary>True when <paramref name="path"/> is strictly inside <paramref name="root"/>. Both must be canonical.</summary>
    public static bool IsInside(string path, string root)
    {
        var prefix = root.EndsWith('\\') ? root : root + '\\';
        return path.Length > prefix.Length && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True when the canonical path is a drive root such as <c>C:\</c>.</summary>
    public static bool IsDriveRoot(string path) => path.Length == 3 && path[1] == ':' && path[2] == '\\';

    /// <summary>The folder names of a canonical path, without the drive.</summary>
    public static IEnumerable<string> Segments(string path) =>
        path.Length <= 3 ? [] : path[3..].Split('\\', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Canonical form of a known folder, or null if it is empty or invalid.</summary>
    internal static string? TryCanonical(string? path) =>
        string.IsNullOrWhiteSpace(path) ? null : Normalize(path, out _);

    /// <summary>
    /// Replaces a drive letter made with <c>subst</c> by the folder it stands for, also when that folder is on another
    /// such drive. <paramref name="queryDevice"/> answers what Windows has behind a drive name such as <c>S:</c>
    /// (<c>\??\C:\Tools</c> for a subst drive, <c>\Device\HarddiskVolume3</c> for a real one). Returns null when the
    /// drive stands for something that is not a local folder, such as a network share.
    /// </summary>
    internal static string? FollowSubst(string full, Func<string, string?> queryDevice)
    {
        const string Prefix = @"\??\";
        for (var depth = 0; depth < 8; depth++)
        {
            if (!IsDriveQualified(full) || queryDevice(full[..2]) is not { } device || !device.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return full;
            }

            var target = TrimEnd(device[Prefix.Length..]);
            if (!IsDriveQualified(target + '\\'))
            {
                return null;
            }

            var rest = full.Length > 3 ? full[3..] : string.Empty;
            full = rest.Length == 0 ? target : TrimEnd(target.TrimEnd('\\') + '\\' + rest);
        }

        return null;
    }

    private static bool IsDriveQualified(string path) =>
        path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/';

    private static string TrimEnd(string full)
    {
        full = full.Replace('/', '\\');
        while (full.Length > 3 && full.EndsWith('\\'))
        {
            full = full[..^1];
        }

        return full;
    }

    // Expands the part of the path that exists; what does not exist stays as written.
    internal static string ExpandShortNames(string full)
    {
        if (!OperatingSystem.IsWindows())
        {
            return full;
        }

        var existing = full;
        var rest = string.Empty;
        while (existing.Length > 3 && !Path.Exists(existing))
        {
            rest = Path.Combine(Path.GetFileName(existing), rest);
            existing = Path.GetDirectoryName(existing)!;
        }

        var buffer = new char[32768];
        var length = NativeMethods.GetLongPathNameW(existing, buffer, buffer.Length);
        if (length <= 0 || length >= buffer.Length)
        {
            return full;
        }

        var expanded = new string(buffer, 0, length);
        return rest.Length == 0 ? expanded : Path.Combine(expanded, rest);
    }

    // "PROGRA~1" style names can point to protected folders under another spelling.
    private static bool IsShortName(string segment)
    {
        var tilde = segment.IndexOf('~', StringComparison.Ordinal);
        return tilde > 0 && tilde + 1 < segment.Length && char.IsAsciiDigit(segment[tilde + 1]);
    }
}
