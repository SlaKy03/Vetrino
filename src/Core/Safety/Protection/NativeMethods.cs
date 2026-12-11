using System.Runtime.InteropServices;

namespace Vetrino.Core.Safety.Protection;

internal static class NativeMethods
{
    /// <summary>Expands 8.3 short names (PROGRA~1) of an existing path to the full names.</summary>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    internal static extern int GetLongPathNameW(string shortPath, [Out] char[] longPath, int bufferLength);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern uint QueryDosDeviceW(string deviceName, [Out] char[] targetPath, uint max);

    /// <summary>What Windows has behind a drive name such as <c>C:</c>: the first entry, or null when it cannot say.</summary>
    internal static string? QueryDosDevice(string drive)
    {
        var buffer = new char[1024];
        var length = QueryDosDeviceW(drive, buffer, (uint)buffer.Length);
        if (length == 0)
        {
            return null;
        }

        var end = Array.IndexOf(buffer, '\0');
        return new string(buffer, 0, end < 0 ? (int)length : end);
    }
}
