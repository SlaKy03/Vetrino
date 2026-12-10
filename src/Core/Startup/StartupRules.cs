using System.Buffers.Binary;

namespace Vetrino.Core.Startup;

/// <summary>
/// The rules about startup items that do not depend on Windows, kept apart so they are tested directly:
/// which items are never changed, which tasks belong to Windows and how Task Manager stores the on/off flag.
/// </summary>
public static class StartupRules
{
    /// <summary>
    /// The Windows Security icon (Windows 10 and 11, and the older Defender one). Vetrino never turns off
    /// a Windows protection, so these are listed but cannot be disabled.
    /// </summary>
    private static readonly string[] ProtectedPrograms = ["SecurityHealthSystray.exe", "MSASCuiL.exe"];

    /// <summary>
    /// Tasks that Windows itself keeps outside the <c>\Microsoft</c> folder: the one Explorer uses to start
    /// programs without administrator rights.
    /// </summary>
    private static readonly string[] ProtectedTasks = [@"\CreateExplorerShellUnelevatedTask"];

    /// <summary>File types that can start something from a Run key, a Startup folder or a task.</summary>
    private static readonly string[] ProgramExtensions = [".exe", ".lnk", ".url", ".bat", ".cmd", ".com", ".vbs", ".js", ".ps1"];

    /// <summary>
    /// The first bytes Task Manager is known to write for an item the user may change: <c>02</c> and
    /// <c>06</c> (on) and <c>03</c> (off). Other values, such as <c>08</c> and <c>09</c>, belong to items
    /// Task Manager shows greyed out (set by a policy or by the program itself) or are not known.
    /// </summary>
    private static readonly byte[] ChangeableStates = [0x02, 0x03, 0x06];

    /// <summary>Size of the flag Task Manager writes: 4 bytes of state and the time it was disabled.</summary>
    public const int ApprovalLength = 12;

    public static bool IsProtected(StartupEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsTask
            ? ProtectedTasks.Contains(entry.Key, StringComparer.OrdinalIgnoreCase) || IsWindowsTaskFolder(TaskFolder(entry.Key))
            : ProtectedPrograms.Contains(ProgramName(entry.Command), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// True for what looks like an updater (its name or its program mentions "update"): it can be turned
    /// off, but the user is told that the program then stops receiving its security fixes.
    /// </summary>
    public static bool IsUpdater(StartupEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Name.Contains("update", StringComparison.OrdinalIgnoreCase)
            || ProgramName(entry.Command).Contains("update", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The folder of a task path: <c>\Vendor\Task</c> gives <c>\Vendor</c>, <c>\Task</c> gives <c>\</c>.</summary>
    public static string TaskFolder(string taskPath)
    {
        ArgumentNullException.ThrowIfNull(taskPath);
        var at = taskPath.LastIndexOf('\\');
        return at <= 0 ? @"\" : taskPath[..at];
    }

    /// <summary>Tasks in the <c>\Microsoft</c> folder belong to Windows: they are not listed at all.</summary>
    public static bool IsWindowsTaskFolder(string folderPath) =>
        folderPath.Equals(@"\Microsoft", StringComparison.OrdinalIgnoreCase)
        || folderPath.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The file name of the program a command line starts: <c>"C:\A B\x.exe" /min</c> and
    /// <c>C:\A B\x.exe /min</c> both give <c>x.exe</c>, and <c>C:\A B\Notes.lnk</c> gives <c>Notes.lnk</c>.
    /// Environment variables are expanded first.
    /// </summary>
    public static string ProgramName(string? command)
    {
        var text = Environment.ExpandEnvironmentVariables(command ?? string.Empty).Trim();
        string path;
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            path = end > 0 ? text[1..end] : text[1..];
        }
        else
        {
            var end = ProgramEnd(text);
            path = end > 0 ? text[..end] : text.Split(' ', 2)[0];
        }

        return path.Trim().TrimEnd('\\', '/').Split('\\', '/')[^1];
    }

    // Where an unquoted program path ends: right after the first file extension that is followed by a
    // space or by the end of the text. Paths may contain spaces, so splitting at the first space is a last resort.
    private static int ProgramEnd(string text)
    {
        var best = -1;
        foreach (var extension in ProgramExtensions)
        {
            for (var at = text.IndexOf(extension, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(extension, at + 1, StringComparison.OrdinalIgnoreCase))
            {
                var after = at + extension.Length;
                if (after == text.Length || char.IsWhiteSpace(text[after]))
                {
                    best = best < 0 ? after : Math.Min(best, after);
                    break;
                }
            }
        }

        return best;
    }

    /// <summary>An even first byte, or no flag at all, means enabled; an odd one means disabled.</summary>
    public static bool IsApproved(byte[]? approval) => approval is not { Length: > 0 } || (approval[0] & 1) == 0;

    /// <summary>
    /// True when the flag has a value Vetrino does not know or that Task Manager does not let the user change:
    /// such an item is left as it is. No flag at all is the normal state of an item never changed.
    /// </summary>
    public static bool IsLocked(byte[]? approval) =>
        approval is { Length: > 0 } && (approval.Length != ApprovalLength || !ChangeableStates.Contains(approval[0]));

    /// <summary>The state an on/off flag stands for.</summary>
    public static StartupStatus Status(byte[]? approval) => new(IsApproved(approval), IsLocked(approval));

    /// <summary>
    /// The flag as Task Manager writes it: <c>02</c> and zeros to enable, <c>03</c> followed by the
    /// time (FILETIME, UTC) to disable.
    /// </summary>
    public static byte[] Approval(bool enabled, DateTimeOffset now)
    {
        var data = new byte[ApprovalLength];
        data[0] = enabled ? (byte)0x02 : (byte)0x03;
        if (!enabled)
        {
            BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(4), now.UtcDateTime.ToFileTimeUtc());
        }

        return data;
    }
}
