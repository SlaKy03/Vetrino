using System.Runtime.Versioning;
using Microsoft.Win32;
using Vetrino.Core.Startup;
using Vetrino.Core.Startup.Windows;
using Vetrino.Core.Tests.Safety;

namespace Vetrino.Core.Tests.Startup;

/// <summary>
/// Uses the real registry, only below HKCU\Software\VetrinoTests: one subkey stands for HKLM and one for
/// HKCU, with the same layout Windows uses, and two temp folders stand for the Startup folders.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsStartupRegistryTests : IDisposable
{
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

    private readonly string _root = @"Software\VetrinoTests\" + Guid.NewGuid().ToString("N");
    private readonly TempFolder _temp = new();
    private readonly StartupRegistryLayout _layout;

    public WindowsStartupRegistryTests()
    {
        _layout = new StartupRegistryLayout
        {
            MachineTestRoot = _root + @"\HKLM",
            UserTestRoot = _root + @"\HKCU",
            UserStartupFolder = _temp.Combine("UserStartup"),
            CommonStartupFolder = _temp.Combine("CommonStartup"),
        };
        Directory.CreateDirectory(_layout.UserStartupFolder);
        Directory.CreateDirectory(_layout.CommonStartupFolder);
    }

    public void Dispose()
    {
        if (OperatingSystem.IsWindows())
        {
            Registry.CurrentUser.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
        }

        _temp.Dispose();
    }

    private WindowsStartupRegistry Registry64() => new(_layout, new FixedTime(new DateTimeOffset(2026, 12, 9, 21, 0, 0, TimeSpan.Zero)));

    private void SetValue(string hive, string key, string name, object value, RegistryValueKind kind = RegistryValueKind.String)
    {
        using var created = Registry.CurrentUser.CreateSubKey($@"{_root}\{hive}\{key}");
        created.SetValue(name, value, kind);
    }

    private object? GetValue(string hive, string key, string name)
    {
        using var opened = Registry.CurrentUser.OpenSubKey($@"{_root}\{hive}\{key}");
        return opened?.GetValue(name);
    }

    private static byte[] Flag(byte first)
    {
        var flag = new byte[StartupRules.ApprovalLength];
        flag[0] = first;
        return flag;
    }

    [Fact]
    public void Read_ListsRunKeysAndStartupFoldersWithTheirState()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        SetValue("HKCU", RunKey, "Chat", @"""C:\Program Files\Chat\chat.exe"" --tray");
        SetValue("HKLM", RunKey, "Audio", @"C:\Program Files\Audio\audio.exe");
        SetValue("HKLM", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Old", @"C:\Old\old.exe");
        SetValue("HKCU", Approved + @"\Run", "Chat", Flag(0x03), RegistryValueKind.Binary);
        SetValue("HKLM", Approved + @"\Run32", "Old", Flag(0x09), RegistryValueKind.Binary);
        File.WriteAllText(Path.Combine(_layout.UserStartupFolder, "Notes.lnk"), "x");
        File.WriteAllText(Path.Combine(_layout.UserStartupFolder, "desktop.ini"), "x");
        File.WriteAllText(Path.Combine(_layout.CommonStartupFolder, "Sync.lnk"), "x");

        var entries = Registry64().Read([]);

        Assert.Equal(5, entries.Count);
        var chat = Assert.Single(entries, e => e.Id == "run:HKCU:Chat");
        Assert.False(chat.IsEnabled);
        Assert.False(chat.IsMachineWide);
        Assert.Equal(@"HKCU\" + RunKey, chat.Location);
        Assert.Equal(@"""C:\Program Files\Chat\chat.exe"" --tray", chat.Command);

        var audio = Assert.Single(entries, e => e.Id == "run:HKLM:Audio");
        Assert.True(audio.IsEnabled);
        Assert.True(audio.IsMachineWide);

        var old = Assert.Single(entries, e => e.Id == "run32:HKLM:Old");
        Assert.False(old.IsEnabled);
        Assert.True(old.IsLocked);

        var notes = Assert.Single(entries, e => e.Id == "folder:HKCU:Notes.lnk");
        Assert.Equal("Notes", notes.Name);
        Assert.Equal(StartupKind.StartupFolder, notes.Kind);
        Assert.Single(entries, e => e.Id == "folder:HKLM:Sync.lnk");
        Assert.DoesNotContain(entries, e => e.Key == "desktop.ini");
    }

    [Fact]
    public void Disable_WritesOnlyTheFlagAndKeepsTheProgram()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        SetValue("HKCU", RunKey, "Chat", "chat.exe");
        var registry = Registry64();
        var chat = Assert.Single(registry.Read([]));

        registry.SetEnabled(chat, false);

        Assert.Equal("chat.exe", GetValue("HKCU", RunKey, "Chat"));
        var flag = Assert.IsType<byte[]>(GetValue("HKCU", Approved + @"\Run", "Chat"));
        Assert.Equal(StartupRules.Approval(false, new DateTimeOffset(2026, 12, 9, 21, 0, 0, TimeSpan.Zero)), flag);
        Assert.Equal(new StartupStatus(false), registry.ReadStatus(chat));
        Assert.False(Assert.Single(registry.Read([])).IsEnabled);
    }

    [Fact]
    public void EnableAfterDisable_GivesBackTheStartingState()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        SetValue("HKLM", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Old", "old.exe");
        var registry = Registry64();
        var old = Assert.Single(registry.Read([]));

        registry.SetEnabled(old, false);
        registry.SetEnabled(old, true);

        Assert.Equal(new StartupStatus(true), registry.ReadStatus(old));
        Assert.Equal(StartupRules.Approval(true, DateTimeOffset.UnixEpoch), Assert.IsType<byte[]>(GetValue("HKLM", Approved + @"\Run32", "Old")));
    }

    [Fact]
    public void StartupFolderItems_UseTheirOwnFlagAndTheFileStays()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        var file = Path.Combine(_layout.CommonStartupFolder, "Sync.lnk");
        File.WriteAllText(file, "x");
        var registry = Registry64();
        var sync = Assert.Single(registry.Read([]));

        registry.SetEnabled(sync, false);

        Assert.True(File.Exists(file));
        Assert.IsType<byte[]>(GetValue("HKLM", Approved + @"\StartupFolder", "Sync.lnk"));
        Assert.Null(GetValue("HKCU", Approved + @"\StartupFolder", "Sync.lnk"));
        Assert.Equal(new StartupStatus(false), registry.ReadStatus(sync));
    }

    [Fact]
    public void AnItemThatIsGone_IsNotFoundAndNoFlagIsWritten()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        SetValue("HKCU", RunKey, "Chat", "chat.exe");
        var registry = Registry64();
        var chat = Assert.Single(registry.Read([]));
        using (var run = Registry.CurrentUser.OpenSubKey($@"{_root}\HKCU\{RunKey}", writable: true))
        {
            run!.DeleteValue("Chat");
        }

        Assert.Null(registry.ReadStatus(chat));
        Assert.Throws<InvalidOperationException>(() => registry.SetEnabled(chat, false));
        Assert.Null(GetValue("HKCU", Approved + @"\Run", "Chat"));
    }

    [Fact]
    public void ALockedItem_IsNeverWritten()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        SetValue("HKCU", RunKey, "Managed", "managed.exe");
        SetValue("HKCU", Approved + @"\Run", "Managed", Flag(0x08), RegistryValueKind.Binary);
        var registry = Registry64();
        var managed = Assert.Single(registry.Read([]));

        Assert.Equal(new StartupStatus(true, true), registry.ReadStatus(managed));
        Assert.Throws<InvalidOperationException>(() => registry.SetEnabled(managed, false));
        Assert.Equal(Flag(0x08), Assert.IsType<byte[]>(GetValue("HKCU", Approved + @"\Run", "Managed")));
    }

    [Fact]
    public void WindowsSecurity_IsNeverWritten()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        SetValue("HKLM", RunKey, "SecurityHealth", @"%windir%\system32\SecurityHealthSystray.exe", RegistryValueKind.ExpandString);
        var registry = Registry64();
        var security = Assert.Single(registry.Read([]));

        Assert.True(security.IsProtected);
        Assert.Throws<InvalidOperationException>(() => registry.SetEnabled(security, false));
        Assert.Null(GetValue("HKLM", Approved + @"\Run", "SecurityHealth"));
    }

    [Fact]
    public void Store_ReadsTheProgramsOfItsRegistry()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        SetValue("HKCU", RunKey, "Chat", "chat.exe");
        var store = new WindowsStartupStore(Registry64());

        var list = store.ReadAll();

        Assert.Contains(list.Entries, e => e.Id == "run:HKCU:Chat");
        Assert.Equal(new StartupStatus(true), store.ReadStatus(list.Find("run:HKCU:Chat")!));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
