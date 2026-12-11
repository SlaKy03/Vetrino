using System.Runtime.Versioning;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Tests.Safety;

public class ProtectedPathsTests
{
    private static readonly PathEnvironment Fake = new()
    {
        WindowsDirectory = @"C:\Windows",
        ProgramDirectories = [@"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData"],
        UsersDirectory = @"C:\Users",
        ProfileDirectories = [@"C:\Users\Anna", @"C:\Users\Public"],
        PersonalDirectories = [@"D:\Redirected\Documents"],
        OwnDirectories = [@"C:\Tools\Vetrino", @"C:\Users\Anna\AppData\Local\Vetrino"],
    };

    private static readonly ProtectedPaths Paths = new(Fake);

    private static bool Allowed(string path) => Paths.Check(path, out _).IsAllowed;

    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"D:\")]
    [InlineData(@"C:\Windows")]
    [InlineData(@"C:\Windows\System32")]
    [InlineData(@"C:\Windows\System32\drivers\etc\hosts")]
    [InlineData(@"C:\Windows\Temp")]
    [InlineData(@"C:\Program Files")]
    [InlineData(@"C:\Program Files (x86)")]
    [InlineData(@"C:\ProgramData")]
    [InlineData(@"C:\ProgramData\Microsoft\Windows Defender")]
    [InlineData(@"C:\Program Files\WindowsApps\App")]
    [InlineData(@"C:\Program Files\dotnet\shared\Microsoft.NETCore.App")]
    [InlineData(@"C:\ProgramData\Package Cache\{1a2b}\setup.exe")]
    [InlineData(@"C:\Windows.old\Users")]
    [InlineData(@"C:\$Windows.~BT\Sources")]
    [InlineData(@"C:\Program Files\Windows Defender")]
    [InlineData(@"C:\Users")]
    [InlineData(@"C:\Users\Anna")]
    [InlineData(@"C:\Users\Anna\AppData")]
    [InlineData(@"C:\Users\Anna\AppData\Local")]
    [InlineData(@"C:\Users\Anna\AppData\Roaming")]
    [InlineData(@"C:\Users\Anna\AppData\Local\Temp")]
    [InlineData(@"C:\Users\Anna\AppData\Roaming\Microsoft\Windows\Start Menu")]
    [InlineData(@"C:\Users\Anna\Documents")]
    [InlineData(@"C:\Users\Anna\Documents\Invoice.pdf")]
    [InlineData(@"C:\Users\Anna\Desktop\notes.txt")]
    [InlineData(@"C:\Users\Anna\Downloads\setup.exe")]
    [InlineData(@"C:\Users\Anna\OneDrive - Contoso\file.docx")]
    [InlineData(@"C:\Users\Public\Desktop\link.lnk")]
    [InlineData(@"D:\Redirected\Documents\file.txt")]
    [InlineData(@"D:\Redirected")]
    [InlineData(@"C:\Tools\Vetrino\Vetrino.exe")]
    [InlineData(@"C:\Tools")]
    [InlineData(@"C:\Users\Anna\AppData\Local\Vetrino\Backups\x.zip")]
    [InlineData(@"C:\System Volume Information")]
    [InlineData(@"D:\$Recycle.Bin\S-1-5-21\file")]
    [InlineData(@"C:\Boot")]
    [InlineData(@"C:\Boot\BCD")]
    [InlineData(@"C:\bootmgr")]
    [InlineData(@"C:\Recovery\WindowsRE\Winre.wim")]
    [InlineData(@"D:\EFI\Microsoft\Boot")]
    [InlineData(@"C:\pagefile.sys")]
    [InlineData(@"C:\hiberfil.sys")]
    [InlineData(@"C:\Config.Msi\1a2b.rbf")]
    [InlineData(@"C:\Documents and Settings")]
    [InlineData(@"D:\Profiles\Marco\NTUSER.DAT")]
    [InlineData(@"D:\Profiles\Marco\ntuser.dat.LOG1")]
    [InlineData(@"D:\Profiles\Marco\AppData\Local\Microsoft\Windows\UsrClass.dat")]
    [InlineData(@"C:\Users\Anna\Projects\invoice-tool\main.cs")]
    [InlineData(@"C:\Users\Anna\.ssh")]
    [InlineData(@"C:\Users\Anna\.ssh\id_ed25519")]
    [InlineData(@"C:\Users\Anna\AppData\Old Vendor")]
    [InlineData(@"C:\Users\Anna\AppData\Local\Microsoft\Edge\User Data")]
    [InlineData(@"C:\Users\Anna\AppData\Roaming\Microsoft\Credentials\x")]
    [InlineData(@"C:\Users\Anna\AppData\Local\Packages\App_8wekyb3d8bbwe")]
    [InlineData(@"C:\Users\Public\Old Vendor")]
    public void ProtectedPaths_AreBlocked(string path)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths");

        var verdict = Paths.Check(path, out _);

        Assert.False(verdict.IsAllowed);
        Assert.False(string.IsNullOrWhiteSpace(verdict.Reason));
    }

    [Theory]
    [InlineData(@"C:\Windows\Temp\old.log")]
    [InlineData(@"C:\Windows\SoftwareDistribution\Download\abc")]
    [InlineData(@"C:\Program Files\Old Vendor")]
    [InlineData(@"C:\Program Files (x86)\Old Vendor\app.exe")]
    [InlineData(@"C:\ProgramData\Old Vendor")]
    [InlineData(@"C:\Users\Anna\AppData\Local\Old Vendor")]
    [InlineData(@"C:\Users\Anna\AppData\Roaming\Old Vendor\settings.ini")]
    [InlineData(@"C:\Users\Anna\AppData\Local\Temp\tmp123.tmp")]
    [InlineData(@"C:\Users\Anna\AppData\LocalLow\Old Vendor")]
    [InlineData(@"D:\Old Stuff")]
    [InlineData(@"D:\Old Stuff\Boot\splash.png")]
    [InlineData(@"C:\Program Files\Old Vendor\Recovery")]
    [InlineData(@"D:\Profiles\Marco\Old Vendor\notes-ntuser.txt")]
    public void LeftoverPaths_AreAllowed(string path)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths");

        Assert.True(Allowed(path), path);
    }

    [Fact]
    public void Check_ReturnsTheCanonicalPath()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths");

        Paths.Check(@"c:\program files\old vendor\", out var canonical);

        Assert.Equal(@"c:\program files\old vendor", canonical);
    }

    [Theory]
    [InlineData(@"C:\Temp\..\Windows\System32")]
    [InlineData(@"C:\windows\system32")]
    [InlineData(@"C:\Windows.\System32")]
    [InlineData(@"C:\PROGRA~1")]
    [InlineData(@"\\?\C:\Windows")]
    public void OtherSpellings_DoNotBypassProtection(string path)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths");

        Assert.False(Allowed(path), path);
    }

    [Fact]
    public void AnExceptionOpensOnlyItsOwnTree()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths");

        // Windows\Temp is open inside Windows, but a profile kept inside Windows stays closed.
        var paths = new ProtectedPaths(Fake with
        {
            ProfileDirectories = [@"C:\Windows\ServiceProfiles\LocalService"],
        });

        Assert.True(paths.Check(@"C:\Windows\Temp\old.log", out _).IsAllowed);
        Assert.False(paths.Check(@"C:\Windows\ServiceProfiles\LocalService\AppData\Local\x.log", out _).IsAllowed);
    }

    [Fact]
    public void Reason_NamesTheProtectedFolder()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths");

        var verdict = Paths.Check(@"C:\Users\Anna\Documents\a.txt", out _);

        Assert.Contains(@"C:\Users\Anna\Documents", verdict.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RealSystem_ProtectsWindowsProfileAndPersonalFolders()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var system = ProtectedPaths.ForSystem(Path.Combine(Path.GetTempPath(), "VetrinoData"));
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] blocked =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            profile,
            Path.GetDirectoryName(profile)!,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "file.txt"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "file.txt"),
            Path.Combine(AppContext.BaseDirectory, "Vetrino.Core.dll"),
        ];

        foreach (var path in blocked)
        {
            Assert.False(system.Check(path, out _).IsAllowed, path);
        }

        Assert.True(system.Check(Path.Combine(Path.GetTempPath(), "some-leftover"), out _).IsAllowed);
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public void RealSystem_ProtectsEveryRegisteredProfile()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var registered = ProfileList.Read();
        var system = ProtectedPaths.ForSystem(Path.Combine(Path.GetTempPath(), "VetrinoData"));

        Assert.NotNull(registered.ProfilesDirectory);
        Assert.NotEmpty(registered.Profiles);
        Assert.False(system.Check(registered.ProfilesDirectory, out _).IsAllowed);
        foreach (var profile in registered.Profiles)
        {
            Assert.False(system.Check(profile, out _).IsAllowed, profile);
            Assert.False(system.Check(Path.Combine(profile, "Documents", "file.txt"), out _).IsAllowed, profile);
        }
    }

    [Fact]
    public void StartedFromTheRootOfADrive_OnlyItsOwnFileIsProtected()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths");

        var paths = new ProtectedPaths(Fake with { OwnDirectories = [@"E:\", @"E:\Vetrino.exe"] });

        Assert.False(paths.Check(@"E:\Vetrino.exe", out _).IsAllowed);
        Assert.False(paths.Check(@"E:\", out _).IsAllowed);
        var verdict = paths.Check(@"E:\Old\leftover.tmp", out _);
        Assert.True(verdict.IsAllowed, verdict.Reason);
    }

    [Fact]
    public void OwnLocation_IsTheFolderUnlessItIsADriveRoot()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;
        var folder = Path.Combine(root, "Tools", "Vetrino");
        var exe = Path.Combine(root, "Vetrino.exe");

        Assert.Equal(folder, PathEnvironment.OwnLocation(folder, Path.Combine(folder, "Vetrino.exe")));
        Assert.Equal(exe, PathEnvironment.OwnLocation(root, exe));
        Assert.Equal(root, PathEnvironment.OwnLocation(root, null));
    }
}
