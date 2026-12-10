namespace Vetrino.Core.Programs.Windows;

/// <summary>Where Windows lists installed programs. Tests point it to a key of their own.</summary>
public sealed record ProgramRegistryLayout
{
    public string UninstallKey { get; init; } = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public string UninstallKey32 { get; init; } = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";

    /// <summary>Only for tests: a subkey of HKCU that stands for HKLM. Empty means the real HKLM.</summary>
    public string MachineTestRoot { get; init; } = string.Empty;

    /// <summary>Only for tests: a subkey of HKCU that stands for HKCU itself. Empty means the real HKCU.</summary>
    public string UserTestRoot { get; init; } = string.Empty;
}
