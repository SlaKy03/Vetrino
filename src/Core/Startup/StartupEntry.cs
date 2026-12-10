namespace Vetrino.Core.Startup;

/// <summary>Where a startup item is defined.</summary>
public enum StartupKind
{
    /// <summary>A value of a <c>Run</c> registry key.</summary>
    RunKey,

    /// <summary>A value of the 32-bit <c>Run</c> key (<c>WOW6432Node</c>), machine-wide only.</summary>
    RunKey32,

    /// <summary>A file in a Startup folder.</summary>
    StartupFolder,

    /// <summary>A scheduled task that is not part of Windows.</summary>
    ScheduledTask,
}

/// <summary>A program that starts with Windows, or a scheduled task that is not part of Windows.</summary>
/// <param name="Id">Stable id used by the console, for example <c>run:HKCU:OneDrive</c> or <c>task:\Vendor\Updater</c>.</param>
/// <param name="Kind">Where the item is defined.</param>
/// <param name="Name">Name shown to the user.</param>
/// <param name="Command">What it runs: a command line, a file or the actions of a task.</param>
/// <param name="Location">Where it was found, such as a registry key, a folder or a task folder.</param>
/// <param name="IsMachineWide">True for every user of the PC (changing it needs administrator rights).</param>
/// <param name="IsEnabled">Current state.</param>
/// <param name="Key">The registry value name, the file name in the Startup folder or the full task path.</param>
/// <param name="IsLocked">True when Task Manager would not let the user change it either: it is left as it is.</param>
public sealed record StartupEntry(
    string Id,
    StartupKind Kind,
    string Name,
    string Command,
    string Location,
    bool IsMachineWide,
    bool IsEnabled,
    string Key,
    bool IsLocked = false)
{
    /// <summary>Part of Windows security: listed, never changed.</summary>
    public bool IsProtected => StartupRules.IsProtected(this);

    /// <summary>Machine-wide items and scheduled tasks can only be changed with administrator rights.</summary>
    public bool NeedsAdministrator => IsMachineWide || Kind == StartupKind.ScheduledTask;

    public bool IsTask => Kind == StartupKind.ScheduledTask;

    /// <summary>Builds the id of an item: the kind, the hive for registry and folder items, and the key.</summary>
    public static string MakeId(StartupKind kind, bool machineWide, string key) => kind switch
    {
        StartupKind.RunKey => $"run:{Hive(machineWide)}:{key}",
        StartupKind.RunKey32 => $"run32:HKLM:{key}",
        StartupKind.StartupFolder => $"folder:{Hive(machineWide)}:{key}",
        StartupKind.ScheduledTask => $"task:{key}",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private static string Hive(bool machineWide) => machineWide ? "HKLM" : "HKCU";
}

/// <summary>The state of an item as read right now.</summary>
/// <param name="IsEnabled">True when it starts.</param>
/// <param name="IsLocked">True when it must be left as it is (see <see cref="StartupRules.IsLocked"/>).</param>
public readonly record struct StartupStatus(bool IsEnabled, bool IsLocked = false);

/// <summary>What was read: the items, and what could not be read and why.</summary>
public sealed record StartupList(IReadOnlyList<StartupEntry> Entries, IReadOnlyList<string> Problems)
{
    public static StartupList Empty { get; } = new([], []);

    /// <summary>Finds an item by id, ignoring case.</summary>
    public StartupEntry? Find(string? id) =>
        Entries.FirstOrDefault(e => e.Id.Equals(id?.Trim(), StringComparison.OrdinalIgnoreCase));
}
