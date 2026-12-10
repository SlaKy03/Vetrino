using System.Runtime.Versioning;
using Microsoft.Win32;
using Vetrino.Core.Programs;
using Vetrino.Core.Programs.Windows;

namespace Vetrino.Core.Tests.Programs;

/// <summary>Uses the real registry, only below HKCU\Software\VetrinoTests, with one subkey for HKLM and one for HKCU.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProgramRegistryTests : IDisposable
{
    private const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string Uninstall32 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";

    private readonly string _root = @"Software\VetrinoTests\" + Guid.NewGuid().ToString("N");
    private readonly WindowsProgramRegistry _registry;

    public WindowsProgramRegistryTests()
    {
        _registry = new WindowsProgramRegistry(new ProgramRegistryLayout
        {
            MachineTestRoot = _root + @"\HKLM",
            UserTestRoot = _root + @"\HKCU",
        });
    }

    public void Dispose()
    {
        if (OperatingSystem.IsWindows())
        {
            Registry.CurrentUser.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
        }
    }

    private void Entry(string hive, string uninstallKey, string name, params (string Name, object Value)[] values)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"{_root}\{hive}\{uninstallKey}\{name}");
        foreach (var (valueName, value) in values)
        {
            key.SetValue(valueName, value);
        }
    }

    [Fact]
    public void ReadAll_ListsTheThreeKeysWithTheirDetails()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry("HKLM", Uninstall, "7-Zip",
            ("DisplayName", "7-Zip 24.09 (x64)"), ("DisplayVersion", "24.09"), ("Publisher", "Igor Pavlov"),
            ("UninstallString", @"""C:\Program Files\7-Zip\Uninstall.exe"""), ("InstallDate", "20261201"),
            ("EstimatedSize", 5800), ("InstallLocation", @"C:\Program Files\7-Zip\"));
        Entry("HKLM", Uninstall32, "{11111111-2222-3333-4444-555555555555}",
            ("DisplayName", "Old Tool"), ("UninstallString", "MsiExec.exe /I{11111111-2222-3333-4444-555555555555}"), ("WindowsInstaller", 1));
        Entry("HKCU", Uninstall, "Chat", ("DisplayName", "Chat"), ("UninstallString", @"C:\Users\Ada\AppData\Local\Chat\Update.exe --uninstall"));

        var list = _registry.ReadAll();

        Assert.Empty(list.Problems);
        Assert.Equal(3, list.Programs.Count);
        var zip = Assert.Single(list.Programs, p => p.Id == "HKLM:7-Zip");
        Assert.Equal("7-Zip 24.09 (x64)", zip.Name);
        Assert.Equal("24.09", zip.Version);
        Assert.Equal("Igor Pavlov", zip.Publisher);
        Assert.Equal(new DateOnly(2026, 12, 1), zip.InstallDate);
        Assert.Equal(5800L, zip.SizeKilobytes);
        Assert.True(zip.IsMachineWide);

        var old = Assert.Single(list.Programs, p => p.Id == "HKLM32:{11111111-2222-3333-4444-555555555555}");
        Assert.True(old.IsWindowsInstaller);
        Assert.Equal(ProgramScope.Machine32, old.Scope);
        Assert.Equal("/x {11111111-2222-3333-4444-555555555555}", old.Uninstaller!.Arguments);

        var chat = Assert.Single(list.Programs, p => p.Id == "HKCU:Chat");
        Assert.False(chat.IsMachineWide);
    }

    [Fact]
    public void ReadAll_LeavesOutWhatInstalledAppsHides()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry("HKLM", Uninstall, "NoName", ("UninstallString", "x.exe"));
        Entry("HKLM", Uninstall, "System", ("DisplayName", "Component"), ("UninstallString", "x.exe"), ("SystemComponent", 1));
        Entry("HKLM", Uninstall, "Patch", ("DisplayName", "Patch"), ("UninstallString", "x.exe"), ("ParentKeyName", "Office"));
        Entry("HKLM", Uninstall, "KB1", ("DisplayName", "Update for Tool"), ("UninstallString", "x.exe"), ("ReleaseType", "Security Update"));
        Entry("HKLM", Uninstall, "NoUninstall", ("DisplayName", "Nothing to run"));
        Entry("HKLM", Uninstall, "Kept", ("DisplayName", "Kept"), ("UninstallString", "x.exe"));

        var list = _registry.ReadAll();

        Assert.Equal("Kept", Assert.Single(list.Programs).Name);
    }

    [Fact]
    public void NumbersWrittenAsText_AreRead()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry("HKCU", Uninstall, "Odd", ("DisplayName", "Odd"), ("UninstallString", "x.exe"), ("NoRemove", "1"), ("EstimatedSize", "2048"));

        var odd = Assert.Single(_registry.ReadAll().Programs);

        Assert.True(odd.NoRemove);
        Assert.Equal(2048L, odd.SizeKilobytes);
    }

    [Fact]
    public void IsInstalled_FollowsTheRegistry()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry("HKCU", Uninstall, "Chat", ("DisplayName", "Chat"), ("UninstallString", "x.exe"));
        var chat = Assert.Single(_registry.ReadAll().Programs);
        Assert.True(_registry.IsInstalled(chat));

        Registry.CurrentUser.DeleteSubKeyTree($@"{_root}\HKCU\{Uninstall}\Chat");

        Assert.False(_registry.IsInstalled(chat));
    }

    [Fact]
    public void NoKeysAtAll_IsAnEmptyListWithoutProblems()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        var list = _registry.ReadAll();

        Assert.Empty(list.Programs);
        Assert.Empty(list.Problems);
    }
}
