namespace Vetrino.Core.Safety;

/// <summary>The kind of change an <see cref="IChange"/> makes. Shown to the user and written to the log.</summary>
public enum ChangeKind
{
    DeleteFile,
    DeleteFolder,
    DeleteRegistryKey,

    /// <summary>Runs a Windows command such as <c>sfc.exe /scannow</c>.</summary>
    RunCommand,

    /// <summary>Stops a Windows service, and the services that depend on it.</summary>
    StopService,

    /// <summary>Starts a Windows service.</summary>
    StartService,

    /// <summary>Renames a folder so that Windows creates it again, without deleting anything.</summary>
    RenameFolder,

    /// <summary>Creates a System Restore point, so the user can go back after a repair.</summary>
    CreateRestorePoint,

    /// <summary>Turns off a program or scheduled task that starts with Windows, without deleting it.</summary>
    DisableStartupItem,

    /// <summary>Turns a startup program or scheduled task back on.</summary>
    EnableStartupItem,

    /// <summary>Runs the uninstaller of an installed program.</summary>
    UninstallProgram,

    /// <summary>Empties the Recycle Bin through Windows. There is no backup.</summary>
    EmptyRecycleBin,

    /// <summary>Deletes a user profile through Windows: its folder and its registry entries, with no backup.</summary>
    DeleteProfile,

    /// <summary>Puts a profile back that Windows replaced with a temporary one: the registry entries are saved first.</summary>
    RepairProfile,

    /// <summary>Removes the documents waiting in the queue of one printer, through the print spooler.</summary>
    PurgePrintQueue,

    /// <summary>Writes the network settings of the PC to a text file among the backups, before they are reset.</summary>
    SaveNetworkSettings,

    /// <summary>Puts a deleted file or folder back from its zip backup, where nothing has taken its place.</summary>
    RestoreBackup,
}
