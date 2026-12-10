using Vetrino.Core.Localization;

namespace Vetrino.Core.Startup;

/// <summary>What the user should know about an item before changing it, shown by the window and the console alike.</summary>
public static class StartupNotes
{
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
