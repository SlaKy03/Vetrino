namespace Vetrino.Core.Repairs;

/// <summary>
/// The repairs offered as shortcuts on the overview page, in the order they are shown. Only the
/// quick, common ones: a shortcut still goes through the confirmation list like the repairs page does.
/// </summary>
public static class QuickActions
{
    public static IReadOnlyList<RepairId> All { get; } =
    [
        RepairId.RestorePoint,
        RepairId.TempFiles,
        RepairId.SystemFiles,
        RepairId.ComponentStore,
        RepairId.DnsCache,
    ];
}
