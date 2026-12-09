using Vetrino.Core.Localization;

namespace Vetrino.Core.Repairs;

/// <summary>What a repair is called and what the user must know before running it.</summary>
public sealed record RepairInfo(
    RepairId Id,
    string CliName,
    string TitleKey,
    string TextKey,
    string? WarningKey = null,
    bool NeedsRestart = false,
    bool IsSlow = false)
{
    public string Title => Text.Get(TitleKey);

    public string Description => Text.Get(TextKey);

    public string? Warning => WarningKey is null ? null : Text.Get(WarningKey);
}

/// <summary>The list of repairs, in the order they are shown.</summary>
public static class RepairCatalog
{
    public static IReadOnlyList<RepairInfo> All { get; } =
    [
        new(RepairId.RestorePoint, "restore", TextKeys.RepairRestorePointTitle, TextKeys.RepairRestorePointText),
        new(RepairId.SystemFiles, "sfc", TextKeys.RepairSystemFilesTitle, TextKeys.RepairSystemFilesText, IsSlow: true),
        new(RepairId.ComponentStore, "dism", TextKeys.RepairComponentStoreTitle, TextKeys.RepairComponentStoreText, IsSlow: true),
        new(RepairId.WindowsUpdate, "update", TextKeys.RepairWindowsUpdateTitle, TextKeys.RepairWindowsUpdateText, TextKeys.RepairWindowsUpdateWarning),
        new(RepairId.DnsCache, "dns", TextKeys.RepairDnsTitle, TextKeys.RepairDnsText),
        new(RepairId.Network, "network", TextKeys.RepairNetworkTitle, TextKeys.RepairNetworkText, TextKeys.RepairNetworkWarning, NeedsRestart: true),
        new(RepairId.TempFiles, "temp", TextKeys.RepairTempTitle, TextKeys.RepairTempText),
    ];

    public static RepairInfo Get(RepairId id) =>
        All.FirstOrDefault(r => r.Id == id) ?? throw new ArgumentOutOfRangeException(nameof(id), id, null);

    /// <summary>Finds a repair by its command-line name, ignoring case.</summary>
    public static RepairInfo? Find(string? cliName) =>
        All.FirstOrDefault(r => r.CliName.Equals(cliName?.Trim(), StringComparison.OrdinalIgnoreCase));
}
