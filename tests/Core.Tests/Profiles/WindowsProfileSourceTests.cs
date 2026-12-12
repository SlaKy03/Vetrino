using System.Runtime.Versioning;
using Microsoft.Win32;
using Vetrino.Core.Profiles;
using Vetrino.Core.Profiles.Windows;

namespace Vetrino.Core.Tests.Profiles;

/// <summary>Uses the real registry, only below HKCU\Software\VetrinoTests, with one subkey that stands for HKLM.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProfileSourceTests : IDisposable
{
    private const string ProfileList = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";

    private readonly string _root = @"Software\VetrinoTests\" + Guid.NewGuid().ToString("N");
    private readonly string _folders = Path.Combine(Path.GetTempPath(), "VetrinoProfiles", Guid.NewGuid().ToString("N"));
    private readonly WindowsProfileSource _source;

    public WindowsProfileSourceTests()
    {
        Directory.CreateDirectory(_folders);
        _source = new WindowsProfileSource(new ProfileRegistryLayout { MachineTestRoot = _root + @"\HKLM" });
    }

    public void Dispose()
    {
        if (OperatingSystem.IsWindows())
        {
            Registry.CurrentUser.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
        }

        try
        {
            Directory.Delete(_folders, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private void Entry(string sid, params (string Name, object Value)[] values)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"{_root}\HKLM\{ProfileList}\{sid}");
        foreach (var (name, value) in values)
        {
            key.SetValue(name, value);
        }
    }

    private string Folder(string name, int bytes)
    {
        var path = Path.Combine(_folders, name);
        Directory.CreateDirectory(path);
        File.WriteAllBytes(Path.Combine(path, "data.bin"), new byte[bytes]);
        return path;
    }

    [Fact]
    public void ReadAll_ListsTheProfilesWithTheirSizeAndLastUse()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        var moment = new DateTime(2026, 11, 28, 18, 42, 0, DateTimeKind.Utc).ToFileTimeUtc();
        Entry(
            "S-1-5-21-111-222-333-1001",
            ("ProfileImagePath", Folder("ada", 2048)),
            ("LocalProfileUnloadTimeHigh", unchecked((int)(uint)(moment >> 32))),
            ("LocalProfileUnloadTimeLow", unchecked((int)(uint)(moment & 0xFFFFFFFF))));
        Entry("S-1-5-18", ("ProfileImagePath", @"C:\Windows\system32\config\systemprofile"));

        var list = _source.ReadAll();

        Assert.Empty(list.Problems);
        Assert.Equal(2, list.Profiles.Count);
        var ada = Assert.Single(list.Users);
        Assert.Equal("S-1-5-21-111-222-333-1001", ada.Sid);
        Assert.Equal(2048, ada.SizeBytes);
        Assert.True(ada.SizeComplete);
        Assert.True(ada.FolderExists);
        Assert.False(ada.IsSignedIn);
        Assert.Equal(new DateTime(2026, 11, 28, 18, 42, 0, DateTimeKind.Utc), ada.LastUse!.Value.ToUniversalTime());
        Assert.True(list.Profiles.Single(p => p.IsService).SizeBytes is null);
    }

    [Fact]
    public void ReadAll_ReportsAMissingFolderWithoutMeasuringIt()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry("S-1-5-21-111-222-333-1002", ("ProfileImagePath", Path.Combine(_folders, "gone")));

        var profile = Assert.Single(_source.ReadAll().Profiles);

        Assert.False(profile.FolderExists);
        Assert.Null(profile.SizeBytes);
    }

    [Fact]
    public void ReadAll_SkipsAKeyWithoutAFolderAndMarksTheBakProfile()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry("S-1-5-21-111-222-333-1003");
        Entry("S-1-5-21-111-222-333-1004.bak", ("ProfileImagePath", Folder("temp", 1)));

        var profile = Assert.Single(_source.ReadAll().Profiles);

        Assert.True(profile.IsLeftover);
        Assert.False(profile.IsSignedIn);
    }

    [Fact]
    public void ReadAll_WithoutTheKeyIsEmpty()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        var list = _source.ReadAll();

        Assert.Empty(list.Profiles);
        Assert.Empty(list.Problems);
    }

    [Fact]
    public void ReadAll_Gentle_GivesTheSameSizesAsANormalRead()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry("S-1-5-21-111-222-333-1001", ("ProfileImagePath", Folder("ada", 2048)));
        Entry("S-1-5-21-111-222-333-1002", ("ProfileImagePath", Folder("bob", 4096)));
        Entry("S-1-5-21-111-222-333-1003", ("ProfileImagePath", Folder("eve", 512)));

        var normal = _source.ReadAll();
        var gentle = _source.ReadAll(new ProfileReadOptions { Gentle = true });

        Assert.Empty(gentle.Problems);
        Assert.Equal(
            normal.Profiles.OrderBy(p => p.Sid, StringComparer.Ordinal).Select(p => (p.Sid, p.SizeBytes, p.SizeComplete)),
            gentle.Profiles.OrderBy(p => p.Sid, StringComparer.Ordinal).Select(p => (p.Sid, p.SizeBytes, p.SizeComplete)));
    }

    [Fact]
    public void ReadAll_ListsTheProfilesFirstThenEachSizeAsItIsMeasured()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry("S-1-5-21-111-222-333-1001", ("ProfileImagePath", Folder("ada", 2048)));
        Entry("S-1-5-21-111-222-333-1002", ("ProfileImagePath", Folder("bob", 4096)));
        Entry("S-1-5-21-111-222-333-1003", ("ProfileImagePath", Path.Combine(_folders, "gone")));
        ProfileList? listed = null;
        var measured = new System.Collections.Concurrent.ConcurrentBag<UserProfile>();

        var list = _source.ReadAll(new ProfileReadOptions
        {
            Listed = l => listed = l,
            Measured = p =>
            {
                Assert.NotNull(listed);
                measured.Add(p);
            },
        });

        Assert.NotNull(listed);
        Assert.Equal(3, listed.Profiles.Count);
        Assert.All(listed.Profiles, p => Assert.Null(p.SizeBytes));
        Assert.Equal(
            list.Profiles.Where(p => p.FolderExists).Select(p => (p.Sid, p.SizeBytes)).OrderBy(x => x.Sid, StringComparer.Ordinal),
            measured.Select(p => (p.Sid, p.SizeBytes)).OrderBy(x => x.Sid, StringComparer.Ordinal));
    }

    [Fact]
    public void ReadAll_ACancelledRead_ThrowsAndIsNotReportedAsAProblem()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry("S-1-5-21-111-222-333-1001", ("ProfileImagePath", Folder("ada", 2048)));
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => _source.ReadAll(new ProfileReadOptions { Cancellation = cancel.Token }));
    }
}
