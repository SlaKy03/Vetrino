using System.Globalization;
using System.Runtime.Versioning;
using Microsoft.Win32;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Programs.Windows;

/// <summary>
/// Installed programs from the three Uninstall keys (64-bit and 32-bit for every user, and the current
/// user), filtered as "Installed apps" does. Only reads: removal is done by each program's uninstaller.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProgramRegistry(ProgramRegistryLayout layout) : IProgramSource
{
    public ProgramList ReadAll()
    {
        var programs = new List<InstalledProgram>();
        var problems = new List<string>();
        foreach (var scope in new[] { ProgramScope.Machine, ProgramScope.Machine32, ProgramScope.User })
        {
            try
            {
                ReadScope(scope, programs, problems);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                problems.Add(Text.Format(TextKeys.ProgramsProblem, $@"{HiveName(scope)}\{KeyOf(scope)}: {ex.Message}"));
            }
        }

        return new ProgramList(programs, problems);
    }

    public bool IsInstalled(InstalledProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);

        using var root = Root(program.Scope);
        using var key = root?.OpenSubKey($@"{KeyOf(program.Scope)}\{program.Key}", writable: false);
        return key is not null && !string.IsNullOrWhiteSpace(key.GetValue("DisplayName") as string);
    }

    private void ReadScope(ProgramScope scope, List<InstalledProgram> programs, List<string> problems)
    {
        using var root = Root(scope);
        using var uninstall = root?.OpenSubKey(KeyOf(scope), writable: false);
        if (uninstall is null)
        {
            return;
        }

        foreach (var name in uninstall.GetSubKeyNames())
        {
            // One entry that cannot be read is reported and skipped; the others are still listed.
            try
            {
                using var key = uninstall.OpenSubKey(name, writable: false);
                if (key is not null && ToProgram(scope, name, key) is { } program)
                {
                    programs.Add(program);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                problems.Add(Text.Format(TextKeys.ProgramsProblem, $@"{HiveName(scope)}\{KeyOf(scope)}\{name}: {ex.Message}"));
            }
        }
    }

    private static InstalledProgram? ToProgram(ProgramScope scope, string name, RegistryKey key)
    {
        var displayName = Value(key, "DisplayName");
        var uninstallString = Value(key, "UninstallString");
        var windowsInstaller = Number(key, "WindowsInstaller") == 1;
        if (!ProgramRules.IsListed(
            displayName,
            uninstallString.Length > 0 || windowsInstaller,
            Number(key, "SystemComponent") == 1,
            Value(key, "ParentKeyName"),
            Value(key, "ReleaseType")))
        {
            return null;
        }

        return new InstalledProgram(
            InstalledProgram.MakeId(scope, name),
            scope,
            name,
            displayName.Trim(),
            Value(key, "DisplayVersion"),
            Value(key, "Publisher"),
            ProgramRules.ParseInstallDate(Value(key, "InstallDate")),
            Value(key, "InstallLocation"),
            Number(key, "EstimatedSize"),
            uninstallString,
            windowsInstaller,
            Number(key, "NoRemove") == 1);
    }

    private static string Value(RegistryKey key, string name) =>
        Convert.ToString(key.GetValue(name), CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;

    // DWORD values; some installers write them as text.
    private static long? Number(RegistryKey key, string name) => key.GetValue(name) switch
    {
        int value => (uint)value,
        long value => value,
        string text when long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
        _ => null,
    };

    private string KeyOf(ProgramScope scope) => scope == ProgramScope.Machine32 ? layout.UninstallKey32 : layout.UninstallKey;

    // The 64-bit view: the 32-bit list is read by its full WOW6432Node path.
    private RegistryKey? Root(ProgramScope scope)
    {
        var machine = scope != ProgramScope.User;
        var testRoot = machine ? layout.MachineTestRoot : layout.UserTestRoot;
        if (testRoot.Length == 0)
        {
            return RegistryKey.OpenBaseKey(machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, RegistryView.Registry64);
        }

        using var user = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        return user.OpenSubKey(testRoot, writable: false);
    }

    private static string HiveName(ProgramScope scope) => scope == ProgramScope.User ? "HKCU" : "HKLM";
}
