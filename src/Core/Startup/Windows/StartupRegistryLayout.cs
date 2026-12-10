namespace Vetrino.Core.Startup.Windows;

/// <summary>
/// Where Windows keeps the startup items and their on/off flags. Tests point it to a key of their own.
/// </summary>
public sealed record StartupRegistryLayout
{
    public string RunKey { get; init; } = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    public string RunKey32 { get; init; } = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>Task Manager keeps the flags here, in the subkeys <c>Run</c>, <c>Run32</c> and <c>StartupFolder</c>.</summary>
    public string ApprovedRoot { get; init; } = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

    public string UserStartupFolder { get; init; } = Environment.GetFolderPath(Environment.SpecialFolder.Startup);

    public string CommonStartupFolder { get; init; } = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);

    /// <summary>
    /// Only for tests: a subkey of HKCU that stands for HKLM, so the machine-wide keys can be written
    /// without administrator rights. Empty means the real HKLM.
    /// </summary>
    public string MachineTestRoot { get; init; } = string.Empty;

    /// <summary>Only for tests: a subkey of HKCU that stands for HKCU itself. Empty means the real HKCU.</summary>
    public string UserTestRoot { get; init; } = string.Empty;

    /// <summary>The subkey of <see cref="ApprovedRoot"/> that holds the flag of an item.</summary>
    public static string ApprovalGroup(StartupKind kind) => kind switch
    {
        StartupKind.RunKey => "Run",
        StartupKind.RunKey32 => "Run32",
        StartupKind.StartupFolder => "StartupFolder",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
