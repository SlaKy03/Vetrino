using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Tests.Safety;

public sealed class SharedDataFolderTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void TheFolderVetrinoMakes_IsSafe()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows permissions");
            return;
        }

        Assert.True(Check(SharedDataFolder.Restricted()));
    }

    [Fact]
    public void AFolderOtherUsersCanWriteTo_IsNotSafe()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows permissions");
            return;
        }

        Assert.False(Check(WithRule(SharedDataFolder.Restricted(), WellKnownSidType.BuiltinUsersSid, FileSystemRights.CreateFiles)));
        Assert.False(Check(WithRule(SharedDataFolder.Restricted(), WellKnownSidType.WorldSid, FileSystemRights.Delete)));
    }

    [Fact]
    public void ReadingForEveryone_IsAllowed()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows permissions");
            return;
        }

        Assert.True(Check(WithRule(SharedDataFolder.Restricted(), WellKnownSidType.BuiltinUsersSid, FileSystemRights.ReadAndExecute)));
    }

    [Fact]
    public void AFolderOwnedByAStandardUser_IsNotSafe()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows permissions");
            return;
        }

        Assert.False(Check(WithOwner(SharedDataFolder.Restricted(), WellKnownSidType.BuiltinUsersSid)));
    }

    [Fact]
    public void AFolderMadeBeforehandByAnotherAccount_IsNotUsed()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows permissions");
            return;
        }

        // A folder in the user's Temp folder is owned by that user and inherits its permissions.
        var folder = _temp.Combine("Made before");
        Directory.CreateDirectory(folder);

        Assert.Null(SharedDataFolder.Prepare(folder));
    }

    [Fact]
    public void ALinkInItsPlace_IsNotUsed()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows links");
            return;
        }

        var target = _temp.Combine("Elsewhere");
        Directory.CreateDirectory(target);
        var link = _temp.Combine("Vetrino");
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Creating links needs administrator rights or developer mode.");
        }

        Assert.Null(SharedDataFolder.Prepare(link));
    }

    [Fact]
    public void ANewFolder_IsMadeForAdministratorsOnly()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows permissions");
            return;
        }
        Assert.SkipUnless(IsElevated(), "Setting Administrators as the owner needs administrator rights.");

        var folder = _temp.Combine("Shared", "Vetrino");
        Directory.CreateDirectory(Path.GetDirectoryName(folder)!);

        Assert.Equal(folder, SharedDataFolder.Prepare(folder));
        Assert.Equal(folder, SharedDataFolder.Prepare(folder));
    }

    [SupportedOSPlatform("windows")]
    private static bool Check(DirectorySecurity security) => SharedDataFolder.IsSafe(security);

    [SupportedOSPlatform("windows")]
    private static DirectorySecurity WithRule(DirectorySecurity security, WellKnownSidType who, FileSystemRights rights)
    {
        security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(who, null), rights, AccessControlType.Allow));
        return security;
    }

    [SupportedOSPlatform("windows")]
    private static DirectorySecurity WithOwner(DirectorySecurity security, WellKnownSidType who)
    {
        security.SetOwner(new SecurityIdentifier(who, null));
        return security;
    }

    private static bool IsElevated()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
