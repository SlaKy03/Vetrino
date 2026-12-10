using Vetrino.Core.Localization;

namespace Vetrino.Core.Programs;

/// <summary>How safe it is to remove a program: green is fine, yellow needs care, red is not advised.</summary>
public enum ProgramRiskLevel
{
    Safe,
    Caution,
    Avoid,
}

/// <summary>The verdict on one program: the level, whether a restart is likely, and the sentence that explains it.</summary>
public sealed record ProgramAssessment(ProgramRiskLevel Level, bool RestartLikely, string ReasonKey);

/// <summary>
/// A cautious guess, from the name and what Windows records, of how risky removing a program is. It never
/// blocks anything by itself (the rules in <see cref="ProgramRules"/> do that); it only tells the user.
/// Pure, so it is tested directly.
/// </summary>
public static class ProgramRisk
{
    /// <summary>Parts of the name that mean a driver or firmware: a wrong removal can break hardware or the boot.</summary>
    private static readonly string[] DriverWords = ["driver", "chipset", "firmware", "bios", "management engine", "serial io", "thunderbolt"];

    /// <summary>Security, remote access and virtualization tools: removing them changes how the PC is protected or reached.</summary>
    private static readonly string[] SensitiveWords =
    [
        "antivirus", "anti-virus", "security", "endpoint", "defender", "firewall", "vpn", "remote desktop", "anydesk", "teamviewer",
        "hyper-v", "virtualbox", "vmware", "docker", "bitlocker", "sql server", "backup",
    ];

    /// <summary>Things that usually ask for a restart when they are removed (drivers, runtimes, virtualization, security).</summary>
    private static readonly string[] RestartWords =
    [
        "driver", "chipset", "firmware", "management engine", "vpn", "hyper-v", "virtualbox", "vmware", "docker",
        "antivirus", "anti-virus", "endpoint", "firewall", "visual c++", ".net", "runtime",
    ];

    public static ProgramAssessment Assess(InstalledProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);

        var name = program.Name;
        var restart = Contains(name, RestartWords) || program.IsWindowsInstaller && program.IsMachineWide && ProgramRules.IsSharedRuntime(program);

        if (program.IsProtected || program.NoRemove)
        {
            return new ProgramAssessment(ProgramRiskLevel.Avoid, false, TextKeys.ProgramsRiskProtected);
        }

        if (program.Uninstaller is null)
        {
            return new ProgramAssessment(ProgramRiskLevel.Avoid, false, TextKeys.ProgramsRiskNoUninstaller);
        }

        if (Contains(name, DriverWords))
        {
            return new ProgramAssessment(ProgramRiskLevel.Avoid, true, TextKeys.ProgramsRiskDriver);
        }

        if (ProgramRules.IsSharedRuntime(program))
        {
            return new ProgramAssessment(ProgramRiskLevel.Caution, restart, TextKeys.ProgramsRiskRuntime);
        }

        if (Contains(name, SensitiveWords))
        {
            return new ProgramAssessment(ProgramRiskLevel.Caution, restart, TextKeys.ProgramsRiskSensitive);
        }

        return new ProgramAssessment(ProgramRiskLevel.Safe, restart, TextKeys.ProgramsRiskSafe);
    }

    private static bool Contains(string name, string[] words) =>
        words.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));
}
