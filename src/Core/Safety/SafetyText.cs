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
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    });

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
