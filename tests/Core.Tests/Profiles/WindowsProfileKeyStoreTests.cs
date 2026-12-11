using System.Runtime.Versioning;
using Microsoft.Win32;
using Vetrino.Core.Profiles.Windows;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Tests.Profiles;

/// <summary>Uses the real registry, only below HKCU\Software\VetrinoTests, with one subkey that stands for HKLM.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProfileKeyStoreTests : IDisposable
{
    private const string ListKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";
    private const string Sid = "S-1-5-21-111-222-333-1001";

    private readonly string _root = @"Software\VetrinoTests\" + Guid.NewGuid().ToString("N");
    private readonly RecordingRegistry _registry = new();
    private readonly WindowsProfileKeyStore _store;

    public WindowsProfileKeyStoreTests() =>
        _store = new WindowsProfileKeyStore(new ProfileRegistryLayout { MachineTestRoot = _root + @"\HKLM" }, _registry);

    public void Dispose()
    {
        if (OperatingSystem.IsWindows())
        {
            Registry.CurrentUser.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
        }
    }

    private void Entry(string name, params (string Name, object Value, RegistryValueKind Kind)[] values)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"{_root}\HKLM\{ListKey}\{name}");
        foreach (var (valueName, value, kind) in values)
        {
            key.SetValue(valueName, value, kind);
        }
    }

    [Fact]
    public void ReadKeys_ListsOnlyAccountIdentifiersWithFolderAndState()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry(Sid + ".bak", ("ProfileImagePath", @"C:\Users\ada", RegistryValueKind.ExpandString), ("State", 0, RegistryValueKind.DWord));
        Entry("NotAnAccount", ("ProfileImagePath", @"C:\Users\x", RegistryValueKind.String));

        var key = Assert.Single(_store.ReadKeys());

        Assert.Equal(Sid + ".bak", key.Name);
        Assert.Equal(@"C:\Users\ada", key.Path);
        Assert.Equal(0, key.State);
    }

    [Fact]
    public void Rename_MovesValuesOfEveryKindAndSubkeys()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry(
            Sid + ".bak",
            ("ProfileImagePath", @"%SystemDrive%\Users\ada", RegistryValueKind.ExpandString),
            ("Sid", new byte[] { 1, 5, 0, 0 }, RegistryValueKind.Binary),
            ("State", 0x104, RegistryValueKind.DWord),
            ("Flags", 0, RegistryValueKind.DWord));
        Entry(Sid + @".bak\Child", ("Value", "x", RegistryValueKind.String));

        _store.Rename(Sid + ".bak", Sid);

        using var list = Registry.CurrentUser.OpenSubKey($@"{_root}\HKLM\{ListKey}")!;
        Assert.Equal([Sid], list.GetSubKeyNames());
        using var moved = list.OpenSubKey(Sid)!;
        Assert.Equal(@"%SystemDrive%\Users\ada", moved.GetValue("ProfileImagePath", null, RegistryValueOptions.DoNotExpandEnvironmentNames));
        Assert.Equal(RegistryValueKind.ExpandString, moved.GetValueKind("ProfileImagePath"));
        Assert.Equal(new byte[] { 1, 5, 0, 0 }, (byte[])moved.GetValue("Sid")!);
        Assert.Equal(0x104, moved.GetValue("State"));
        Assert.Equal("x", moved.OpenSubKey("Child")!.GetValue("Value"));
    }

    [Fact]
    public void Rename_RefusesAnExistingTarget()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry(Sid + ".bak", ("ProfileImagePath", @"C:\Users\ada", RegistryValueKind.String));
        Entry(Sid, ("ProfileImagePath", @"C:\Users\TEMP", RegistryValueKind.String));

        Assert.Throws<IOException>(() => _store.Rename(Sid + ".bak", Sid));
        Assert.Equal(2, _store.ReadKeys().Count);
    }

    [Fact]
    public void ResetState_SetsStateAndRefCountToZero()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry(Sid, ("State", 0x104, RegistryValueKind.DWord), ("RefCount", 3, RegistryValueKind.DWord));

        _store.ResetState(Sid);

        using var key = Registry.CurrentUser.OpenSubKey($@"{_root}\HKLM\{ListKey}\{Sid}")!;
        Assert.Equal(0, key.GetValue("State"));
        Assert.Equal(0, key.GetValue("RefCount"));
    }

    [Fact]
    public void Delete_RemovesTheEntryAndItsSubkeys()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Entry(Sid, ("ProfileImagePath", @"C:\Users\TEMP", RegistryValueKind.String));
        Entry(Sid + @"\Child");

        _store.Delete(Sid);

        Assert.Empty(_store.ReadKeys());
    }

    [Theory]
    [InlineData("")]
    [InlineData("ProfileList")]
    [InlineData(@"S-1-5-21-1\..\Other")]
    [InlineData("S-1-5-21-1-2-3-1001.old")]
    [InlineData(@"..\..\Run")]
    public void EveryChangeRefusesANameThatIsNotAnAccountIdentifier(string name)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        Assert.Throws<ArgumentException>(() => _store.Delete(name));
        Assert.Throws<ArgumentException>(() => _store.Rename(name, Sid));
        Assert.Throws<ArgumentException>(() => _store.Rename(Sid, name));
        Assert.Throws<ArgumentException>(() => _store.ResetState(name));
        Assert.Throws<ArgumentException>(() => _store.Export(name, "x.reg"));
    }

    [Fact]
    public void Export_AsksTheRegistryStoreForTheEntry()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        _store.Export(Sid + ".bak", "backup.reg");

        Assert.Equal("backup.reg", _registry.File);
        Assert.Equal(Sid + ".bak", _registry.Key!.Segments[^1]);
        Assert.Contains("ProfileList", _registry.Key.Segments);
    }

    private sealed class RecordingRegistry : IRegistryStore
    {
        public RegistryKeyPath? Key { get; private set; }

        public string? File { get; private set; }

        public bool KeyExists(RegistryKeyPath key) => true;

        public void Export(RegistryKeyPath key, string regFile)
        {
            Key = key;
            File = regFile;
        }

        public void DeleteTree(RegistryKeyPath key) => throw new NotSupportedException();
    }
}
