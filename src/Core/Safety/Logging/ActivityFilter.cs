namespace Vetrino.Core.Safety.Logging;

/// <summary>Which part of Vetrino a run came from, told by the kinds of change it made.</summary>
public enum ActivityCategory
{
    /// <summary>Cleanup and other deletions: temporary files, Recycle Bin, update downloads, backups, leftovers.</summary>
    Cleanup,

    /// <summary>Repairs: commands, renamed folders, restore points.</summary>
    Repairs,

    /// <summary>Startup items turned off or on.</summary>
    Startup,

    /// <summary>Programs uninstalled.</summary>
    Programs,
}

/// <summary>Sorts runs into categories for the filter of the activity page.</summary>
public static class ActivityCategories
{
    public static IReadOnlyList<ActivityCategory> All { get; } =
        [ActivityCategory.Cleanup, ActivityCategory.Repairs, ActivityCategory.Startup, ActivityCategory.Programs];

    /// <summary>
    /// The category of a run. The most specific kind wins: an uninstall, then a startup change, then anything a
    /// repair does. A run with only deletions, services and the Recycle Bin is a cleanup.
    /// </summary>
    public static ActivityCategory Of(IEnumerable<ChangeKind> kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);

        var set = kinds.ToHashSet();
        if (set.Contains(ChangeKind.UninstallProgram))
        {
            return ActivityCategory.Programs;
        }

        if (set.Contains(ChangeKind.DisableStartupItem) || set.Contains(ChangeKind.EnableStartupItem))
        {
            return ActivityCategory.Startup;
        }

        if (set.Contains(ChangeKind.RunCommand) || set.Contains(ChangeKind.RenameFolder) || set.Contains(ChangeKind.CreateRestorePoint) || set.Contains(ChangeKind.RepairProfile) || set.Contains(ChangeKind.PurgePrintQueue) || set.Contains(ChangeKind.SaveNetworkSettings) || set.Contains(ChangeKind.RestoreBackup))
        {
            return ActivityCategory.Repairs;
        }

        return ActivityCategory.Cleanup;
    }
}

/// <summary>
/// What the activity page shows. <see cref="Category"/> keeps the runs of one part of Vetrino,
/// <see cref="OnlyProblems"/> keeps the changes that failed or were refused, <see cref="Search"/> keeps the changes
/// whose text contains it (all the changes of a run whose title contains it). The default shows everything.
/// </summary>
public sealed record ActivityFilter(ActivityCategory? Category = null, bool OnlyProblems = false, string? Search = null)
{
    public static ActivityFilter None { get; } = new();

    public bool IsEmpty => Category is null && !OnlyProblems && string.IsNullOrWhiteSpace(Search);

    /// <summary>A change that needs attention: it failed, or a safety rule refused it.</summary>
    public static bool IsProblem(ChangeOutcome outcome) => outcome is ChangeOutcome.Failed or ChangeOutcome.Blocked;
}
