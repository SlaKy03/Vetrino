using Vetrino.Core.Localization;

namespace Vetrino.Core.Startup;

/// <summary>The kind of note an item carries, for the mark shown next to it.</summary>
public enum StartupNoteKind
{
    None,

    /// <summary>It keeps a program up to date: turning it off stops security fixes.</summary>
    Updater,

    /// <summary>Part of Windows security: never changed.</summary>
    Protected,

    /// <summary>Greyed out in Task Manager (set by a policy or by the program): left as it is.</summary>
    Locked,
}

/// <summary>What the user should know about an item before changing it, shown by the window and the console alike.</summary>
public static class StartupNotes
{
    /// <summary>Which note the item carries, if any; the same order as <see cref="For"/>.</summary>
    public static StartupNoteKind Kind(StartupEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsProtected ? StartupNoteKind.Protected
            : entry.IsLocked ? StartupNoteKind.Locked
            : StartupRules.IsUpdater(entry) ? StartupNoteKind.Updater
            : StartupNoteKind.None;
    }

    /// <summary>
    /// Why the item cannot be changed (Windows security, greyed out in Task Manager), or what turning it
    /// off costs (an updater stops fixing its program). Empty for an ordinary item.
    /// </summary>
    public static IReadOnlyList<string> For(StartupEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (entry.IsProtected)
        {
            return [Text.Get(TextKeys.StartupProtectedShort)];
        }

        if (entry.IsLocked)
        {
            return [Text.Get(TextKeys.StartupLockedShort)];
        }

        return StartupRules.IsUpdater(entry) ? [Text.Get(TextKeys.StartupUpdaterHint)] : [];
    }

    /// <summary>True when the item may be turned off or on by Vetrino at all (administrator rights aside).</summary>
    public static bool CanChange(StartupEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return !entry.IsProtected && !entry.IsLocked;
    }
}
