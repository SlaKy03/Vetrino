namespace Vetrino.Core.Safety.Protection;

/// <summary>
/// A registry key in canonical form, for example <c>HKLM\SOFTWARE\Vendor</c>.
/// Accepts the short (HKLM) and long (HKEY_LOCAL_MACHINE) hive names and the
/// "Computer\" prefix that regedit adds when a path is copied.
/// </summary>
public sealed record RegistryKeyPath
{
    private static readonly (string Short, string Long, RegistryHive Hive)[] Hives =
    [
        ("HKLM", "HKEY_LOCAL_MACHINE", RegistryHive.LocalMachine),
        ("HKCU", "HKEY_CURRENT_USER", RegistryHive.CurrentUser),
        ("HKU", "HKEY_USERS", RegistryHive.Users),
        ("HKCR", "HKEY_CLASSES_ROOT", RegistryHive.ClassesRoot),
        ("HKCC", "HKEY_CURRENT_CONFIG", RegistryHive.CurrentConfig),
    ];

    private RegistryKeyPath(RegistryHive hive, IReadOnlyList<string> segments)
    {
        Hive = hive;
        Segments = segments;
    }

    public RegistryHive Hive { get; }

    /// <summary>The key names below the hive. Empty for the hive itself.</summary>
    public IReadOnlyList<string> Segments { get; }

    /// <summary>The path below the hive, for example <c>SOFTWARE\Vendor</c>.</summary>
    public string SubKey => string.Join('\\', Segments);

    /// <summary>Short hive name as understood by reg.exe, for example HKLM.</summary>
    public string HiveName => Hives.First(h => h.Hive == Hive).Short;

    /// <summary>True when the text starts with a hive name, so it is meant as a registry key.</summary>
    public static bool LooksLikeKey(string? text) =>
        !string.IsNullOrWhiteSpace(text) && FindHive(StripPrefix(text.Trim())) is not null;

    /// <summary>Parses a key path; returns null when it is not a valid key.</summary>
    public static RegistryKeyPath? TryParse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var trimmed = StripPrefix(text.Trim()).TrimEnd('\\');
        var parts = trimmed.Split('\\');
        if (FindHive(trimmed) is not { } hive || parts.Skip(1).Any(p => p.Length == 0 || p.Trim().Length != p.Length))
        {
            return null;
        }

        return new RegistryKeyPath(hive, parts[1..]);
    }

    public bool IsSameOrInside(RegistryKeyPath other) =>
        Hive == other.Hive
        && Segments.Count >= other.Segments.Count
        && other.Segments.Select((s, i) => string.Equals(s, Segments[i], StringComparison.OrdinalIgnoreCase)).All(x => x);

    public bool IsInside(RegistryKeyPath other) => Segments.Count > other.Segments.Count && IsSameOrInside(other);

    /// <summary>Builds a key from already validated parts.</summary>
    internal static RegistryKeyPath Create(RegistryHive hive, IEnumerable<string> segments) => new(hive, [.. segments]);

    public bool Equals(RegistryKeyPath? other) =>
        other is not null && Segments.Count == other.Segments.Count && IsSameOrInside(other);

    public override int GetHashCode() => HashCode.Combine(Hive, Segments.Count);

    public override string ToString() => Segments.Count == 0 ? HiveName : $"{HiveName}\\{SubKey}";

    private static string StripPrefix(string text)
    {
        foreach (var prefix in new[] { @"Computer\", @"Computer/" })
        {
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return text[prefix.Length..];
            }
        }

        return text;
    }

    private static RegistryHive? FindHive(string text)
    {
        var first = text.Split('\\', 2)[0];
        foreach (var (shortName, longName, hive) in Hives)
        {
            if (first.Equals(shortName, StringComparison.OrdinalIgnoreCase)
                || first.Equals(longName, StringComparison.OrdinalIgnoreCase))
            {
                return hive;
            }
        }

        return null;
    }
}
