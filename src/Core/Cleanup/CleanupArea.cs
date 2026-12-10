using Vetrino.Core.Localization;

namespace Vetrino.Core.Cleanup;

/// <summary>The places the Cleanup page can free space in.</summary>
public enum CleanupArea
{
    /// <summary>Temp folder of the current user. Backed up like every deletion.</summary>
    UserTemp,

    /// <summary>The shared <c>Windows\Temp</c> folder. Needs administrator rights; backed up.</summary>
    WindowsTemp,

    /// <summary>Files Windows Update has downloaded. Windows downloads again what it still needs, so no backup.</summary>
    UpdateDownloads,

    /// <summary>The Recycle Bin of the current user, emptied by Windows. No backup.</summary>
    RecycleBin,

    /// <summary>Vetrino's own backups older than a week. No backup of a backup.</summary>
    OldBackups,
}

/// <summary>Name, explanation and command-line name of a cleanup area.</summary>
public sealed record CleanupAreaInfo(CleanupArea Area, string CliName, string TitleKey, string DescriptionKey, bool KeepsBackup)
{
    public string Title => Text.Get(TitleKey);

    public string Description => Text.Get(DescriptionKey);
}

/// <summary>Every cleanup area, in the order the page and the console show them.</summary>
public static class CleanupCatalog
{
    public static IReadOnlyList<CleanupAreaInfo> All { get; } =
    [
        new(CleanupArea.UserTemp, "temp", TextKeys.CleanupUserTempTitle, TextKeys.CleanupUserTempText, KeepsBackup: true),
        new(CleanupArea.WindowsTemp, "wintemp", TextKeys.CleanupWindowsTempTitle, TextKeys.CleanupWindowsTempText, KeepsBackup: true),
        new(CleanupArea.UpdateDownloads, "updates", TextKeys.CleanupUpdatesTitle, TextKeys.CleanupUpdatesText, KeepsBackup: false),
        new(CleanupArea.RecycleBin, "bin", TextKeys.CleanupBinTitle, TextKeys.CleanupBinText, KeepsBackup: false),
        new(CleanupArea.OldBackups, "backups", TextKeys.CleanupBackupsTitle, TextKeys.CleanupBackupsText, KeepsBackup: false),
    ];

    public static CleanupAreaInfo Get(CleanupArea area) => All.First(a => a.Area == area);

    /// <summary>Finds an area by its command-line name, ignoring case. Null when there is none.</summary>
    public static CleanupAreaInfo? Find(string cliName) =>
        All.FirstOrDefault(a => a.CliName.Equals(cliName, StringComparison.OrdinalIgnoreCase));
}
