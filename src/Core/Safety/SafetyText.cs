using Vetrino.Core.Localization;

namespace Vetrino.Core.Safety;

/// <summary>Translated names of change kinds and outcomes, for the window and the console.</summary>
public static class SafetyText
{
    public static string Describe(ChangeKind kind) => Text.Get(kind switch
    {
        ChangeKind.DeleteFile => TextKeys.SafetyKindDeleteFile,
        ChangeKind.DeleteFolder => TextKeys.SafetyKindDeleteFolder,
        ChangeKind.DeleteRegistryKey => TextKeys.SafetyKindDeleteRegistryKey,
        ChangeKind.RunCommand => TextKeys.SafetyKindRunCommand,
        ChangeKind.StopService => TextKeys.SafetyKindStopService,
        ChangeKind.StartService => TextKeys.SafetyKindStartService,
        ChangeKind.RenameFolder => TextKeys.SafetyKindRenameFolder,
        ChangeKind.CreateRestorePoint => TextKeys.SafetyKindCreateRestorePoint,
        ChangeKind.DisableStartupItem => TextKeys.SafetyKindDisableStartupItem,
        ChangeKind.EnableStartupItem => TextKeys.SafetyKindEnableStartupItem,
        ChangeKind.UninstallProgram => TextKeys.SafetyKindUninstallProgram,
        ChangeKind.EmptyRecycleBin => TextKeys.SafetyKindEmptyRecycleBin,
        ChangeKind.PurgePrintQueue => TextKeys.SafetyKindPurgePrintQueue,
        ChangeKind.DeleteProfile => TextKeys.SafetyKindDeleteProfile,
        ChangeKind.RepairProfile => TextKeys.SafetyKindRepairProfile,
        ChangeKind.SaveNetworkSettings => TextKeys.SafetyKindSaveNetworkSettings,
        ChangeKind.RestoreBackup => TextKeys.SafetyKindRestoreBackup,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    });

    /// <summary>
    /// The warnings of the changes that cannot be undone and are about to be made, each one once, in the order of
    /// the plan. Changes that will be skipped do not count. Empty when everything can be undone.
    /// </summary>
    public static IReadOnlyList<string> Warnings(IReadOnlyList<PlannedChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        return [.. changes
            .Where(c => c.Check.IsReady)
            .Select(c => c.Change)
            .OfType<IIrreversibleChange>()
            .Select(c => c.Warning)
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .Distinct(StringComparer.Ordinal)];
    }

    /// <summary>One line of the confirmation list: the kind, the target, and a mark when it cannot be undone.</summary>
    public static string DescribeLine(IChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        var line = $"{Describe(change.Kind)}: {change.Target}";
        return change is IIrreversibleChange ? $"{line} ({Text.Get(TextKeys.ConfirmIrreversibleMark)})" : line;
    }

    public static string Describe(ChangeOutcome outcome) => Text.Get(outcome switch
    {
        ChangeOutcome.Simulated => TextKeys.SafetyOutcomeSimulated,
        ChangeOutcome.Applied => TextKeys.SafetyOutcomeApplied,
        ChangeOutcome.Blocked => TextKeys.SafetyOutcomeBlocked,
        ChangeOutcome.NotFound => TextKeys.SafetyOutcomeNotFound,
        ChangeOutcome.Cancelled => TextKeys.SafetyOutcomeCancelled,
        ChangeOutcome.Failed => TextKeys.SafetyOutcomeFailed,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null),
    });
}
