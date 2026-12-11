using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Vetrino.Core.Safety;

/// <summary>
/// The folder for logs and backups shared by every administrator of the PC: <c>%ProgramData%\Vetrino</c>.
/// Every user may create folders in ProgramData, so a standard user could make this one first, or put a link
/// in its place, and read or swap what an administrator later saves there. Vetrino therefore creates it with
/// access for Administrators and SYSTEM only, and uses it only when it is a real folder owned by them that
/// nobody else can change; otherwise the folder of the current account is used, as before.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class SharedDataFolder
{
    // NT SERVICE\TrustedInstaller, the owner of many Windows folders.
    private const string TrustedInstaller = "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";

    private const FileSystemRights Changes =
        FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.WriteExtendedAttributes
        | FileSystemRights.WriteAttributes | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles
        | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier LocalSystem = new(WellKnownSidType.LocalSystemSid, null);

    public static string DefaultPath
    {
        get
        {
            var common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            return string.IsNullOrEmpty(common) ? string.Empty : Path.Combine(common, AppInfo.Name);
        }
    }

    /// <summary>Creates the folder if needed and returns it when it is safe to use, otherwise null.</summary>
    public static string? Prepare(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        try
        {
            var folder = new DirectoryInfo(path);
            if (!folder.Exists)
            {
                // Does nothing when someone made the folder in the meantime: the check below then decides.
                folder.Create(Restricted());
            }

            folder.Refresh();
            return IsSafe(folder) ? folder.FullName : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Owner Administrators, full control for Administrators and SYSTEM, nothing inherited from ProgramData.</summary>
    internal static DirectorySecurity Restricted()
    {
        var security = new DirectorySecurity();
        security.SetOwner(Administrators);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var sid in new[] { Administrators, LocalSystem })
        {
            security.AddAccessRule(new FileSystemAccessRule(
                sid,
                FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));
        }

        return security;
    }

    internal static bool IsSafe(DirectoryInfo folder)
    {
        // A link or junction in its place could lead anywhere.
        if (!folder.Exists || folder.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return false;
        }

        return IsSafe(folder.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access));
    }

    /// <summary>Owned by Administrators, SYSTEM or TrustedInstaller, and nobody else may change what is in it.</summary>
    internal static bool IsSafe(DirectorySecurity security)
    {
        if (security.GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner || !IsTrusted(owner))
        {
            return false;
        }

        foreach (FileSystemAccessRule rule in security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType == AccessControlType.Allow
                && (rule.FileSystemRights & Changes) != 0
                && (rule.IdentityReference is not SecurityIdentifier sid || !IsTrusted(sid)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsTrusted(SecurityIdentifier sid) =>
        sid == Administrators || sid == LocalSystem || sid.Value == TrustedInstaller;
}
