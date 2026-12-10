using Vetrino.Core.Localization;

namespace Vetrino.Core.Safety.Protection;

/// <summary>
/// Decides whether a registry key may be deleted, with the same two kinds of
/// protection as <see cref="ProtectedPaths"/>: protected keys (the key and its
/// parents can never be deleted, its subkeys may be) and protected trees
/// (nothing inside can be deleted, apart from the listed exceptions of that tree,
/// such as the uninstall entries inside the Microsoft key). Hive roots are always protected, and a key
/// in another user's hive (HKU\&lt;SID&gt;\...) follows the current-user rules.
/// </summary>
public sealed class ProtectedRegistryKeys
{
    private static readonly string[] TreeKeys =
    [
        @"HKLM\SYSTEM", @"HKLM\SAM", @"HKLM\SECURITY", @"HKLM\HARDWARE", @"HKLM\BCD00000000",
        @"HKLM\COMPONENTS", @"HKLM\SCHEMA", @"HKLM\DRIVERS", @"HKCC", @"HKCR",
        @"HKLM\SOFTWARE\Policies", @"HKCU\Software\Policies",
        @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon",
        @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options",
        @"HKLM\SOFTWARE\Microsoft\Windows Defender", @"HKLM\SOFTWARE\Microsoft\Cryptography",
        @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing",
        @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate",
        @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies",
        @"HKCU\Software\Microsoft\Windows\CurrentVersion\Policies",
        @"HKLM\SOFTWARE\Microsoft", @"HKCU\Software\Microsoft",
    ];

    // The keys of the Microsoft trees where other programs register themselves, so leftovers may be removed.
    private static readonly (string Tree, string Exception)[] TreeExceptionKeys =
    [
        (@"HKLM\SOFTWARE\Microsoft", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        (@"HKLM\SOFTWARE\Microsoft", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths"),
        (@"HKCU\Software\Microsoft", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall"),
        (@"HKCU\Software\Microsoft", @"HKCU\Software\Microsoft\Windows\CurrentVersion\App Paths"),
    ];

    private static readonly string[] ProtectedKeys =
    [
        @"HKLM\SOFTWARE", @"HKLM\SOFTWARE\Microsoft", @"HKLM\SOFTWARE\Classes",
        @"HKLM\SOFTWARE\Microsoft\Windows", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion",
        @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
        @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
        @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce",
        @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths",
        @"HKLM\SOFTWARE\Microsoft\Windows NT", @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion",
        @"HKLM\SOFTWARE\WOW6432Node", @"HKLM\SOFTWARE\WOW6432Node\Microsoft",
        @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
        @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
        @"HKCU\Software", @"HKCU\Software\Microsoft", @"HKCU\Software\Classes",
        @"HKCU\Software\Microsoft\Windows", @"HKCU\Software\Microsoft\Windows\CurrentVersion",
        @"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall",
        @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run",
        @"HKCU\Software\Microsoft\Windows\CurrentVersion\RunOnce",
        @"HKCU\Environment", @"HKCU\Control Panel", @"HKCU\Keyboard Layout",
    ];

    // Direct children of these keys are file types and COM registrations: protected.
    // Deeper keys, such as CLSID\{id}, may be removed as leftovers.
    private static readonly string[] ProtectedChildrenKeys =
    [
        @"HKLM\SOFTWARE\Classes", @"HKCU\Software\Classes",
    ];

    // Deepest first, so the reason names the most precise key.
    private readonly RegistryKeyPath[] _trees = [.. Parse(TreeKeys).OrderByDescending(k => k.Segments.Count)];
    private readonly (RegistryKeyPath Tree, RegistryKeyPath Exception)[] _treeExceptions =
        [.. TreeExceptionKeys.Select(e => (Parse([e.Tree])[0], Parse([e.Exception])[0]))];
    private readonly RegistryKeyPath[] _keys = Parse(ProtectedKeys);
    private readonly RegistryKeyPath[] _childrenOf = Parse(ProtectedChildrenKeys);

    /// <summary>Checks a key. <paramref name="key"/> is set when the text is a valid key.</summary>
    public ProtectionVerdict Check(string? text, out RegistryKeyPath? key)
    {
        key = RegistryKeyPath.TryParse(text);
        return key is null
            ? ProtectionVerdict.Blocked(Text.Format(TextKeys.SafetyReasonInvalidKey, text ?? string.Empty))
            : Check(key);
    }

    public ProtectionVerdict Check(RegistryKeyPath key)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (key.Segments.Count == 0)
        {
            return Blocked(TextKeys.SafetyReasonProtected, key);
        }

        // HKU\<SID> is a whole user hive: below it the current-user rules apply,
        // and HKU\<SID>_Classes is that user's Software\Classes.
        var effective = key;
        if (key.Hive == RegistryHive.Users)
        {
            if (key.Segments.Count == 1)
            {
                return Blocked(TextKeys.SafetyReasonProtected, key);
            }

            var rest = key.Segments.Skip(1);
            effective = key.Segments[0].EndsWith("_Classes", StringComparison.OrdinalIgnoreCase)
                ? RegistryKeyPath.Create(RegistryHive.CurrentUser, ["Software", "Classes", .. rest])
                : RegistryKeyPath.Create(RegistryHive.CurrentUser, rest);
        }

        // A 32-bit view (WOW6432Node) holds the same kind of keys as the native
        // one, so it is also checked as the key it mirrors.
        var verdict = CheckEffective(key, effective);
        if (verdict.IsAllowed && NativeEquivalent(effective) is { } native)
        {
            verdict = CheckEffective(key, native);
        }

        return verdict;
    }

    private ProtectionVerdict CheckEffective(RegistryKeyPath key, RegistryKeyPath effective)
    {
        foreach (var protectedKey in _keys.Concat(_trees))
        {
            if (effective.Equals(protectedKey))
            {
                return Blocked(TextKeys.SafetyReasonProtected, key);
            }

            if (protectedKey.IsInside(effective))
            {
                return Blocked(TextKeys.SafetyReasonContainsProtected, protectedKey);
            }
        }

        foreach (var tree in _trees)
        {
            if (effective.IsInside(tree) && !_treeExceptions.Any(e => e.Tree.Equals(tree) && effective.IsInside(e.Exception)))
            {
                return Blocked(TextKeys.SafetyReasonInsideProtected, tree);
            }
        }

        foreach (var parent in _childrenOf)
        {
            if (effective.IsInside(parent) && effective.Segments.Count == parent.Segments.Count + 1)
            {
                return Blocked(TextKeys.SafetyReasonProtected, key);
            }
        }

        return ProtectionVerdict.Allowed;
    }

    /// <summary>
    /// The native key that a 32-bit view mirrors: <c>SOFTWARE\WOW6432Node\X</c>
    /// and <c>Software\Classes\Wow6432Node\X</c> become <c>SOFTWARE\X</c> and
    /// <c>Software\Classes\X</c>. Null when the key is not in a 32-bit view.
    /// </summary>
    internal static RegistryKeyPath? NativeEquivalent(RegistryKeyPath key)
    {
        ArgumentNullException.ThrowIfNull(key);

        var segments = key.Segments;
        for (var i = 1; i < segments.Count - 1; i++)
        {
            if (!string.Equals(segments[i], "WOW6432Node", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var inSoftware = i == 1 && string.Equals(segments[0], "Software", StringComparison.OrdinalIgnoreCase);
            var inClasses = i == 2
                && string.Equals(segments[0], "Software", StringComparison.OrdinalIgnoreCase)
                && string.Equals(segments[1], "Classes", StringComparison.OrdinalIgnoreCase);
            if (inSoftware || inClasses)
            {
                return RegistryKeyPath.Create(key.Hive, segments.Where((_, index) => index != i));
            }
        }

        return null;
    }

    private static ProtectionVerdict Blocked(string textKey, RegistryKeyPath key) =>
        ProtectionVerdict.Blocked(Text.Format(textKey, key.ToString()));

    private static RegistryKeyPath[] Parse(IEnumerable<string> keys) =>
        [.. keys.Select(k => RegistryKeyPath.TryParse(k) ?? throw new InvalidOperationException($"Bad built-in key {k}"))];
}
