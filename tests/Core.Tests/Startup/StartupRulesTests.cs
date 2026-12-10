using System.Buffers.Binary;
using Vetrino.Core.Startup;

namespace Vetrino.Core.Tests.Startup;

public class StartupRulesTests
{
    private static StartupEntry Program(string command, string name = "Item") =>
        new("run:HKCU:" + name, StartupKind.RunKey, name, command, "test", false, true, name);

    private static StartupEntry Task(string path, string command = "") =>
        new("task:" + path, StartupKind.ScheduledTask, path[(path.LastIndexOf('\\') + 1)..], command, "test", true, true, path);

    [Theory]
    [InlineData(@"""C:\Program Files\App\app.exe"" /min", "app.exe")]
    [InlineData(@"C:\Program Files\App\app.exe /min", "app.exe")]
    [InlineData(@"C:\Tools\tool.EXE", "tool.EXE")]
    [InlineData(@"rundll32.exe C:\x\y.dll,Start", "rundll32.exe")]
    [InlineData(@"C:\Users\Me\Start Menu\Programs\Startup\Notes.lnk", "Notes.lnk")]
    [InlineData(@"""C:\Unclosed\quote.exe", "quote.exe")]
    [InlineData("plain", "plain")]
    [InlineData("", "")]
    public void ProgramName_IsTheFileNameOfWhatStarts(string command, string expected) =>
        Assert.Equal(expected, StartupRules.ProgramName(command));

    [Fact]
    public void ProgramName_ExpandsEnvironmentVariables()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "%windir% is set on Windows");

        Assert.Equal("SecurityHealthSystray.exe", StartupRules.ProgramName(@"%windir%\system32\SecurityHealthSystray.exe"));
    }

    [Theory]
    [InlineData(@"C:\Windows\system32\SecurityHealthSystray.exe")]
    [InlineData(@"""C:\Windows\System32\SECURITYHEALTHSYSTRAY.EXE""")]
    [InlineData(@"""C:\Program Files\Windows Defender\MSASCuiL.exe""")]
    public void WindowsSecurityIcon_IsProtected(string command) =>
        Assert.True(StartupRules.IsProtected(Program(command)));

    [Fact]
    public void OtherPrograms_AreNotProtected() =>
        Assert.False(StartupRules.IsProtected(Program(@"""C:\Program Files\Vendor\SecurityHealthHelper.exe""")));

    [Theory]
    [InlineData(@"\CreateExplorerShellUnelevatedTask", true)]
    [InlineData(@"\createexplorershellunelevatedtask", true)]
    [InlineData(@"\Microsoft\Windows\Defrag\ScheduledDefrag", true)]
    [InlineData(@"\GoogleUpdateTaskMachineUA", false)]
    [InlineData(@"\Vendor\Backup", false)]
    [InlineData(@"\MicrosoftEdgeUpdateTaskMachineCore", false)]
    public void Tasks_OfWindowsAreProtected(string path, bool expected) =>
        Assert.Equal(expected, StartupRules.IsProtected(Task(path)));

    [Fact]
    public void ATaskIsNeverProtectedByItsCommand() =>
        Assert.False(StartupRules.IsProtected(Task(@"\Vendor\Tray", @"C:\Windows\system32\SecurityHealthSystray.exe")));

    [Theory]
    [InlineData(@"\Microsoft", true)]
    [InlineData(@"\microsoft\Windows\Defrag", true)]
    [InlineData(@"\MicrosoftEdge", false)]
    [InlineData(@"\", false)]
    [InlineData(@"\Vendor\Microsoft", false)]
    public void IsWindowsTaskFolder_OnlyMatchesTheMicrosoftFolder(string folder, bool expected) =>
        Assert.Equal(expected, StartupRules.IsWindowsTaskFolder(folder));

    [Theory]
    [InlineData(@"\Task", @"\")]
    [InlineData(@"\Vendor\Task", @"\Vendor")]
    [InlineData(@"\A\B\Task", @"\A\B")]
    [InlineData("Task", @"\")]
    public void TaskFolder_IsTheParentPath(string path, string expected) =>
        Assert.Equal(expected, StartupRules.TaskFolder(path));

    [Theory]
    [InlineData("GoogleUpdateTaskMachineUA", "", true)]
    [InlineData("Acrobat", @"""C:\Program Files\Adobe\AdobeARMUpdater.exe""", true)]
    [InlineData("OneDrive", @"""C:\Users\Me\OneDrive.exe"" /background", false)]
    public void IsUpdater_LooksAtTheNameAndTheProgram(string name, string command, bool expected) =>
        Assert.Equal(expected, StartupRules.IsUpdater(Program(command, name)));

    [Fact]
    public void NoFlag_MeansEnabledAndChangeable()
    {
        Assert.True(StartupRules.IsApproved(null));
        Assert.True(StartupRules.IsApproved([]));
        Assert.False(StartupRules.IsLocked(null));
        Assert.Equal(new StartupStatus(true, false), StartupRules.Status(null));
    }

    [Theory]
    [InlineData(0x02, true, false)]
    [InlineData(0x06, true, false)]
    [InlineData(0x03, false, false)]
    [InlineData(0x08, true, true)]
    [InlineData(0x09, false, true)]
    [InlineData(0x07, false, true)]
    [InlineData(0x00, true, true)]
    public void Flag_GivesTheStateAndWhetherItMayChange(byte first, bool enabled, bool locked)
    {
        var flag = new byte[StartupRules.ApprovalLength];
        flag[0] = first;

        Assert.Equal(new StartupStatus(enabled, locked), StartupRules.Status(flag));
    }

    [Fact]
    public void AFlagOfAnUnknownLength_IsLocked() =>
        Assert.True(StartupRules.IsLocked([0x02, 0, 0, 0]));

    [Fact]
    public void Approval_Enabled_IsTwoAndZeros()
    {
        var flag = StartupRules.Approval(true, DateTimeOffset.UtcNow);

        Assert.Equal(StartupRules.ApprovalLength, flag.Length);
        Assert.Equal(0x02, flag[0]);
        Assert.All(flag.Skip(1), b => Assert.Equal(0, b));
        Assert.Equal(new StartupStatus(true, false), StartupRules.Status(flag));
    }

    [Fact]
    public void Approval_Disabled_IsThreeAndTheTime()
    {
        var now = new DateTimeOffset(2026, 12, 9, 22, 30, 0, TimeSpan.FromHours(1));

        var flag = StartupRules.Approval(false, now);

        Assert.Equal(StartupRules.ApprovalLength, flag.Length);
        Assert.Equal(new byte[] { 0x03, 0, 0, 0 }, flag[..4]);
        Assert.Equal(now.UtcDateTime, DateTime.FromFileTimeUtc(BinaryPrimitives.ReadInt64LittleEndian(flag.AsSpan(4))));
        Assert.Equal(new StartupStatus(false, false), StartupRules.Status(flag));
    }

    [Fact]
    public void MakeId_IsStableAndShowsWhereTheItemIs()
    {
        Assert.Equal("run:HKCU:OneDrive", StartupEntry.MakeId(StartupKind.RunKey, false, "OneDrive"));
        Assert.Equal("run:HKLM:Tool", StartupEntry.MakeId(StartupKind.RunKey, true, "Tool"));
        Assert.Equal("run32:HKLM:Old", StartupEntry.MakeId(StartupKind.RunKey32, true, "Old"));
        Assert.Equal("folder:HKCU:Notes.lnk", StartupEntry.MakeId(StartupKind.StartupFolder, false, "Notes.lnk"));
        Assert.Equal(@"task:\Vendor\Update", StartupEntry.MakeId(StartupKind.ScheduledTask, true, @"\Vendor\Update"));
    }

    [Fact]
    public void Find_IgnoresCaseAndSpaces()
    {
        var entry = Program("x.exe", "Tool");
        var list = new StartupList([entry], []);

        Assert.Same(entry, list.Find("  RUN:hkcu:tool "));
        Assert.Null(list.Find("run:HKLM:Tool"));
        Assert.Null(list.Find(null));
    }

    [Fact]
    public void MachineWideItemsAndTasks_NeedAdministratorRights()
    {
        Assert.False(Program("x.exe").NeedsAdministrator);
        Assert.True((Program("x.exe") with { IsMachineWide = true }).NeedsAdministrator);
        Assert.True(Task(@"\Vendor\Task").NeedsAdministrator);
    }

    [Fact]
    public void NoteKind_ProtectedBeforeLockedBeforeUpdater()
    {
        Assert.Equal(StartupNoteKind.Protected, StartupNotes.Kind(Program(@"C:\Windows\system32\SecurityHealthSystray.exe", "SecurityHealth")));
        Assert.Equal(StartupNoteKind.Locked, StartupNotes.Kind(Program(@"C:\Apps\Updater\updater.exe", "Updater") with { IsLocked = true }));
        Assert.Equal(StartupNoteKind.Updater, StartupNotes.Kind(Program(@"C:\Apps\Updater\updater.exe", "Updater")));
        Assert.Equal(StartupNoteKind.None, StartupNotes.Kind(Program(@"C:\Apps\Chat\chat.exe", "Chat")));
    }
}
