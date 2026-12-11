using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Vetrino.Core.Profiles.Windows;

/// <summary>
/// Deletes a profile with <c>DeleteProfile</c> of the user environment library: the same function Windows uses
/// for System Properties, User Profiles. Windows removes the folder and the registry entries together, so nothing
/// is left half-deleted, and refuses a profile that is loaded.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProfileRemover : IProfileRemover
{
    public void Delete(string sid)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sid);

        if (!DeleteProfileW(sid, null, null))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    [DllImport("userenv.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteProfileW(string sidString, string? profilePath, string? computerName);
}
