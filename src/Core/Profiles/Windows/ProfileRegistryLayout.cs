namespace Vetrino.Core.Profiles.Windows;

/// <summary>Where Windows lists user profiles. Tests point it to a key of their own.</summary>
public sealed record ProfileRegistryLayout
{
    public string ProfileListKey { get; init; } = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";

    /// <summary>Only for tests: a subkey of HKCU that stands for HKLM. Empty means the real HKLM.</summary>
    public string MachineTestRoot { get; init; } = string.Empty;

    /// <summary>Time allowed to measure one profile folder.</summary>
    public TimeSpan SizeBudget { get; init; } = TimeSpan.FromMinutes(2);
}
