using System.Runtime.InteropServices;

namespace Vetrino.Core.Safety.Protection;

internal static class NativeMethods
{
    /// <summary>Expands 8.3 short names (PROGRA~1) of an existing path to the full names.</summary>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    internal static extern int GetLongPathNameW(string shortPath, [Out] char[] longPath, int bufferLength);
}
