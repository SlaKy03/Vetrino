using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;

namespace Vetrino.Core.Settings;

/// <summary>
/// Who Vetrino runs as and who is signed in to the session it runs in. In helpdesk work they often differ: the
/// technician types an administrator account when Windows asks, and Vetrino then sees that account's Temp folder,
/// startup items, Recycle Bin and activity log, not those of the person at the PC.
/// </summary>
/// <param name="ProcessUser">The account Vetrino runs as, such as <c>CONTOSO\helpdesk-admin</c>.</param>
/// <param name="SessionUser">The account signed in to the session, or null when Windows does not say.</param>
public sealed record SessionUsers(string ProcessUser, string? SessionUser)
{
    /// <summary>True when Vetrino runs as another account than the one signed in.</summary>
    public bool IsOtherUser =>
        !string.IsNullOrWhiteSpace(SessionUser)
        && !string.IsNullOrWhiteSpace(ProcessUser)
        && !string.Equals(Bare(ProcessUser), Bare(SessionUser), StringComparison.OrdinalIgnoreCase);

    /// <summary>The accounts of this process and of its session; both empty where Windows is not there to ask.</summary>
    public static SessionUsers FromSystem() =>
        OperatingSystem.IsWindows() ? Read() : new SessionUsers(Environment.UserName, null);

    // "PC\anna" and "anna" are the same account when one side gives no domain.
    private static string Bare(string name)
    {
        var text = name.Trim();
        return text.Contains('\\', StringComparison.Ordinal) ? text : "\\" + text;
    }

    [SupportedOSPlatform("windows")]
    private static SessionUsers Read()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var session = SessionQuery(WtsDomainName) is { Length: > 0 } domain && SessionQuery(WtsUserName) is { Length: > 0 } user
            ? $"{domain}\\{user}"
            : null;
        return new SessionUsers(identity.Name, session);
    }

    private const int WtsUserName = 5;
    private const int WtsDomainName = 7;
    private static readonly IntPtr CurrentServer = IntPtr.Zero;
    private const int CurrentSession = -1;

    [SupportedOSPlatform("windows")]
    private static string? SessionQuery(int infoClass)
    {
        if (!WTSQuerySessionInformationW(CurrentServer, CurrentSession, infoClass, out var buffer, out _))
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(buffer);
        }
        finally
        {
            WTSFreeMemory(buffer);
        }
    }

    [DllImport("wtsapi32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool WTSQuerySessionInformationW(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out uint bytes);

    [DllImport("wtsapi32.dll", ExactSpelling = true)]
    private static extern void WTSFreeMemory(IntPtr memory);
}
