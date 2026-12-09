using System.Globalization;
using System.Text.RegularExpressions;

namespace Vetrino.Core.Events;

/// <summary>A blue screen stop code: its number, its official name and the most likely cause.</summary>
public sealed record StopCodeInfo(uint Code, string Name, StopCause Cause);

/// <summary>
/// The common blue screen (bug check) codes. A code that is not listed is still
/// reported by its number; only the explanation is missing.
/// </summary>
public static partial class StopCodes
{
    private static readonly Dictionary<uint, StopCodeInfo> Known = new StopCodeInfo[]
    {
        new(0x0000000A, "IRQL_NOT_LESS_OR_EQUAL", StopCause.Driver),
        new(0x0000001A, "MEMORY_MANAGEMENT", StopCause.Memory),
        new(0x0000001E, "KMODE_EXCEPTION_NOT_HANDLED", StopCause.Driver),
        new(0x00000024, "NTFS_FILE_SYSTEM", StopCause.Disk),
        new(0x0000003B, "SYSTEM_SERVICE_EXCEPTION", StopCause.Driver),
        new(0x0000004E, "PFN_LIST_CORRUPT", StopCause.Memory),
        new(0x00000050, "PAGE_FAULT_IN_NONPAGED_AREA", StopCause.Memory),
        new(0x00000077, "KERNEL_STACK_INPAGE_ERROR", StopCause.Disk),
        new(0x0000007A, "KERNEL_DATA_INPAGE_ERROR", StopCause.Disk),
        new(0x0000007B, "INACCESSIBLE_BOOT_DEVICE", StopCause.Disk),
        new(0x0000007E, "SYSTEM_THREAD_EXCEPTION_NOT_HANDLED", StopCause.Driver),
        new(0x0000007F, "UNEXPECTED_KERNEL_MODE_TRAP", StopCause.Hardware),
        new(0x0000009F, "DRIVER_POWER_STATE_FAILURE", StopCause.Power),
        new(0x000000A0, "INTERNAL_POWER_ERROR", StopCause.Power),
        new(0x000000BE, "ATTEMPTED_WRITE_TO_READONLY_MEMORY", StopCause.Driver),
        new(0x000000C2, "BAD_POOL_CALLER", StopCause.Driver),
        new(0x000000C4, "DRIVER_VERIFIER_DETECTED_VIOLATION", StopCause.Driver),
        new(0x000000C5, "DRIVER_CORRUPTED_EXPOOL", StopCause.Driver),
        new(0x000000D1, "DRIVER_IRQL_NOT_LESS_OR_EQUAL", StopCause.Driver),
        new(0x000000E2, "MANUALLY_INITIATED_CRASH", StopCause.Manual),
        new(0x000000EA, "THREAD_STUCK_IN_DEVICE_DRIVER", StopCause.Graphics),
        new(0x000000EF, "CRITICAL_PROCESS_DIED", StopCause.SystemFiles),
        new(0x000000F4, "CRITICAL_OBJECT_TERMINATION", StopCause.Disk),
        new(0x00000101, "CLOCK_WATCHDOG_TIMEOUT", StopCause.Hardware),
        new(0x00000109, "CRITICAL_STRUCTURE_CORRUPTION", StopCause.Hardware),
        new(0x00000116, "VIDEO_TDR_FAILURE", StopCause.Graphics),
        new(0x00000117, "VIDEO_TDR_TIMEOUT_DETECTED", StopCause.Graphics),
        new(0x00000119, "VIDEO_SCHEDULER_INTERNAL_ERROR", StopCause.Graphics),
        new(0x00000124, "WHEA_UNCORRECTABLE_ERROR", StopCause.Hardware),
        new(0x00000133, "DPC_WATCHDOG_VIOLATION", StopCause.Driver),
        new(0x00000139, "KERNEL_SECURITY_CHECK_FAILURE", StopCause.Driver),
        new(0x0000013A, "KERNEL_MODE_HEAP_CORRUPTION", StopCause.Driver),
        new(0x00000154, "UNEXPECTED_STORE_EXCEPTION", StopCause.Disk),
        new(0xC000021A, "STATUS_SYSTEM_PROCESS_TERMINATED", StopCause.SystemFiles),
        new(0xC0000221, "STATUS_IMAGE_CHECKSUM_MISMATCH", StopCause.SystemFiles),
    }.ToDictionary(info => info.Code);

    // The code is the first 8-digit hexadecimal number of the message. The parameters
    // that follow have 16 digits on 64-bit Windows, so the lookahead skips them, and
    // digits are language independent, so this works on a Windows in any language.
    [GeneratedRegex("0x([0-9a-fA-F]{8})(?![0-9a-fA-F])", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();

    public static StopCodeInfo? Find(uint code) => Known.GetValueOrDefault(code);

    /// <summary>The code written as Windows shows it, for example <c>0x000000D1</c>.</summary>
    public static string Format(uint code) => string.Create(CultureInfo.InvariantCulture, $"0x{code:X8}");

    /// <summary>Reads the stop code from the text of the "rebooted from a bugcheck" event.</summary>
    public static uint? Extract(string? message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return null;
        }

        var match = CodePattern().Match(message);
        return match.Success && uint.TryParse(match.Groups[1].Value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code)
            ? code
            : null;
    }
}
