namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string AdviceTitle = "Events.Advice.Title";
    public const string AdviceNote = "Events.Advice.Note";
    public const string AdviceRunRepairs = "Events.Advice.RunRepairs";
    public const string AdviceBackup = "Events.Advice.Backup";
    public const string AdviceRestorePoint = "Events.Advice.RestorePoint";
    public const string AdviceComponentStore = "Events.Advice.ComponentStore";
    public const string AdviceSystemFiles = "Events.Advice.SystemFiles";
    public const string AdviceMemoryTest = "Events.Advice.MemoryTest";
    public const string AdviceDiskCheck = "Events.Advice.DiskCheck";
    public const string AdviceDrivers = "Events.Advice.Drivers";
    public const string AdviceGraphicsDriver = "Events.Advice.GraphicsDriver";
    public const string AdvicePowerAndHeat = "Events.Advice.PowerAndHeat";
    public const string AdviceRemoveNewHardware = "Events.Advice.RemoveNewHardware";
    public const string AdviceWindowsUpdates = "Events.Advice.WindowsUpdates";
    public const string AdviceResetWindowsUpdate = "Events.Advice.ResetWindowsUpdate";
    public const string AdviceRestartService = "Events.Advice.RestartService";
    public const string AdviceReinstallApp = "Events.Advice.ReinstallApp";

    private static string[] AdviceKeys() =>
    [
        AdviceTitle,
        AdviceNote,
        AdviceRunRepairs,
        AdviceBackup,
        AdviceRestorePoint,
        AdviceComponentStore,
        AdviceSystemFiles,
        AdviceMemoryTest,
        AdviceDiskCheck,
        AdviceDrivers,
        AdviceGraphicsDriver,
        AdvicePowerAndHeat,
        AdviceRemoveNewHardware,
        AdviceWindowsUpdates,
        AdviceResetWindowsUpdate,
        AdviceRestartService,
        AdviceReinstallApp,
    ];
}
