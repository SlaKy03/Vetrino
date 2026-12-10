using System.Globalization;
using System.Runtime.Versioning;
using Microsoft.Win32;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Startup.Windows;

/// <summary>
/// Startup programs from the <c>Run</c> keys and the Startup folders. Turning one off writes only the
/// flag Task Manager uses (<c>Explorer\StartupApproved</c>): the program, its registry value and its
/// shortcut are never touched, and no other key can be written.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsStartupRegistry(StartupRegistryLayout layout, TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>
    /// Reads the three Run keys and the two Startup folders. A source that cannot be read is skipped and
    /// reported in <paramref name="problems"/>, so it does not hide the others.
    /// </summary>
    public IReadOnlyList<StartupEntry> Read(ICollection<string> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);

        var entries = new List<StartupEntry>();
        ReadSource(problems, $@"HKLM\{layout.RunKey}", () => ReadRunKey(entries, StartupKind.RunKey, machineWide: true, layout.RunKey));
        ReadSource(problems, $@"HKLM\{layout.RunKey32}", () => ReadRunKey(entries, StartupKind.RunKey32, machineWide: true, layout.RunKey32));
        ReadSource(problems, $@"HKCU\{layout.RunKey}", () => ReadRunKey(entries, StartupKind.RunKey, machineWide: false, layout.RunKey));
        ReadSource(problems, layout.CommonStartupFolder, () => ReadFolder(entries, machineWide: true, layout.CommonStartupFolder));
        ReadSource(problems, layout.UserStartupFolder, () => ReadFolder(entries, machineWide: false, layout.UserStartupFolder));
        return entries;
    }

    private static void ReadSource(ICollection<string> problems, string source, Action read)
    {
        try
        {
            read();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            problems.Add(Text.Format(TextKeys.StartupProblemPrograms, $"{source}: {ex.Message}"));
        }
    }

    public StartupStatus? ReadStatus(StartupEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Exists(entry) ? StartupRules.Status(ReadApproval(entry)) : null;
    }

    /// <summary>
    /// Writes the on/off flag of the item and nothing else. The rules are checked again here, so this
    /// class alone can never change a protected item, a greyed-out one or one that is gone.
    /// </summary>
    public void SetEnabled(StartupEntry entry, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.IsTask || entry.IsProtected || !Exists(entry) || StartupRules.IsLocked(ReadApproval(entry)))
        {
            throw new InvalidOperationException(entry.Id);
        }

        using var root = Root(entry.IsMachineWide);
        using var approved = root.CreateSubKey(ApprovalKey(entry.Kind), writable: true);
        approved.SetValue(entry.Key, StartupRules.Approval(enabled, _time.GetUtcNow()), RegistryValueKind.Binary);
    }

    private byte[]? ReadApproval(StartupEntry entry)
    {
        using var root = Root(entry.IsMachineWide);
        using var approved = root.OpenSubKey(ApprovalKey(entry.Kind), writable: false);
        return approved?.GetValue(entry.Key) as byte[];
    }

    private void ReadRunKey(List<StartupEntry> entries, StartupKind kind, bool machineWide, string runKey)
    {
        using var root = Root(machineWide);
        using var key = root.OpenSubKey(runKey, writable: false);
        if (key is null)
        {
            return;
        }

        using var approved = root.OpenSubKey(ApprovalKey(kind), writable: false);
        foreach (var name in key.GetValueNames().Where(n => n.Length > 0))
        {
            var command = Convert.ToString(key.GetValue(name), CultureInfo.InvariantCulture) ?? string.Empty;
            var status = StartupRules.Status(approved?.GetValue(name) as byte[]);
            entries.Add(new StartupEntry(
                StartupEntry.MakeId(kind, machineWide, name),
                kind,
                name,
                command,
                $@"{HiveName(machineWide)}\{runKey}",
                machineWide,
                status.IsEnabled,
                name,
                status.IsLocked));
        }
    }

    private void ReadFolder(List<StartupEntry> entries, bool machineWide, string folder)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            return;
        }

        using var root = Root(machineWide);
        using var approved = root.OpenSubKey(ApprovalKey(StartupKind.StartupFolder), writable: false);
        foreach (var file in Directory.EnumerateFiles(folder))
        {
            var name = Path.GetFileName(file);
            if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var status = StartupRules.Status(approved?.GetValue(name) as byte[]);
            entries.Add(new StartupEntry(
                StartupEntry.MakeId(StartupKind.StartupFolder, machineWide, name),
                StartupKind.StartupFolder,
                Path.GetFileNameWithoutExtension(name),
                file,
                folder,
                machineWide,
                status.IsEnabled,
                name,
                status.IsLocked));
        }
    }

    // The item itself must still be there: a flag for something that no longer exists is never written.
    private bool Exists(StartupEntry entry)
    {
        switch (entry.Kind)
        {
            case StartupKind.RunKey or StartupKind.RunKey32:
                using (var root = Root(entry.IsMachineWide))
                using (var key = root.OpenSubKey(entry.Kind == StartupKind.RunKey32 ? layout.RunKey32 : layout.RunKey, writable: false))
                {
                    return key?.GetValueNames().Contains(entry.Key, StringComparer.OrdinalIgnoreCase) == true;
                }

            case StartupKind.StartupFolder:
                var folder = entry.IsMachineWide ? layout.CommonStartupFolder : layout.UserStartupFolder;
                return !string.IsNullOrEmpty(folder) && File.Exists(Path.Combine(folder, entry.Key));

            default:
                return false;
        }
    }

    private string ApprovalKey(StartupKind kind) => $@"{layout.ApprovedRoot}\{StartupRegistryLayout.ApprovalGroup(kind)}";

    // The 64-bit view: the machine-wide Run key of 64-bit programs, with the 32-bit one read by its full path.
    private RegistryKey Root(bool machineWide)
    {
        var testRoot = machineWide ? layout.MachineTestRoot : layout.UserTestRoot;
        if (testRoot.Length == 0)
        {
            return RegistryKey.OpenBaseKey(machineWide ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, RegistryView.Registry64);
        }

        using var user = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        return user.CreateSubKey(testRoot, writable: true);
    }

    private static string HiveName(bool machineWide) => machineWide ? "HKLM" : "HKCU";
}
