namespace Vetrino.Core.Programs;

/// <summary>Where a program is registered: for every user (64-bit or 32-bit view) or for the current user only.</summary>
public enum ProgramScope
{
    /// <summary><c>HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall</c>.</summary>
    Machine,

    /// <summary><c>HKLM\SOFTWARE\WOW6432Node\...\Uninstall</c>: 32-bit programs for every user.</summary>
    Machine32,

    /// <summary><c>HKCU\...\Uninstall</c>: installed for the current user only.</summary>
    User,
}

/// <summary>A program as Windows lists it in "Installed apps" (the Uninstall keys of the registry).</summary>
/// <param name="Id">Stable id used by the console, for example <c>HKLM:{GUID}</c>, <c>HKLM32:App</c> or <c>HKCU:App</c>.</param>
/// <param name="Scope">Which Uninstall key lists it.</param>
/// <param name="Key">The name of its subkey under the Uninstall key.</param>
/// <param name="Name">DisplayName.</param>
/// <param name="Version">DisplayVersion, or empty.</param>
/// <param name="Publisher">Publisher, or empty.</param>
/// <param name="InstallDate">InstallDate, when Windows recorded it.</param>
/// <param name="InstallLocation">InstallLocation, or empty.</param>
/// <param name="SizeKilobytes">EstimatedSize, when known.</param>
/// <param name="UninstallString">The command Windows runs to remove it, or empty.</param>
/// <param name="IsWindowsInstaller">True for an MSI package (WindowsInstaller = 1).</param>
/// <param name="NoRemove">True when the program asks not to be removed (NoRemove = 1).</param>
public sealed record InstalledProgram(
    string Id,
    ProgramScope Scope,
    string Key,
    string Name,
    string Version,
    string Publisher,
    DateOnly? InstallDate,
    string InstallLocation,
    long? SizeKilobytes,
    string UninstallString,
    bool IsWindowsInstaller,
    bool NoRemove)
{
    /// <summary>Programs for every user can only be removed with administrator rights.</summary>
    public bool IsMachineWide => Scope != ProgramScope.User;

    public bool IsProtected => ProgramRules.IsProtected(this);

    /// <summary>The command that removes it, or null when Vetrino cannot run it safely.</summary>
    public UninstallCommand? Uninstaller => UninstallCommand.For(this);

    public static string MakeId(ProgramScope scope, string key) => scope switch
    {
        ProgramScope.Machine => "HKLM:" + key,
        ProgramScope.Machine32 => "HKLM32:" + key,
        ProgramScope.User => "HKCU:" + key,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, null),
    };
}

/// <summary>What was read: the programs, and the sources that could not be read and why.</summary>
public sealed record ProgramList(IReadOnlyList<InstalledProgram> Programs, IReadOnlyList<string> Problems)
{
    public static ProgramList Empty { get; } = new([], []);

    /// <summary>Finds a program by id, ignoring case.</summary>
    public InstalledProgram? Find(string? id) =>
        Programs.FirstOrDefault(p => p.Id.Equals(id?.Trim(), StringComparison.OrdinalIgnoreCase));
}
