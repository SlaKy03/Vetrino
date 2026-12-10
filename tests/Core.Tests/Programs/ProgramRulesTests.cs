using Vetrino.Core.Programs;

namespace Vetrino.Core.Tests.Programs;

public class ProgramRulesTests
{
    internal static InstalledProgram Program(
        string name = "Tool",
        string uninstall = @"""C:\Program Files\Tool\uninstall.exe""",
        string key = "Tool",
        ProgramScope scope = ProgramScope.Machine,
        bool msi = false,
        bool noRemove = false,
        string version = "1.0") =>
        new(InstalledProgram.MakeId(scope, key), scope, key, name, version, "Vendor", null, string.Empty, null, uninstall, msi, noRemove);

    [Theory]
    [InlineData("Tool", true, false, null, null, true)]
    [InlineData("", true, false, null, null, false)]
    [InlineData("  ", true, false, null, null, false)]
    [InlineData("Tool", false, false, null, null, false)]
    [InlineData("Tool", true, true, null, null, false)]
    [InlineData("Tool", true, false, "Parent", null, false)]
    [InlineData("Tool", true, false, null, "Update", false)]
    [InlineData("Tool", true, false, null, "Security Update", false)]
    [InlineData("Tool", true, false, null, "hotfix", false)]
    [InlineData("Tool", true, false, null, "Application", true)]
    public void IsListed_ShowsWhatInstalledAppsShows(string name, bool uninstaller, bool system, string? parent, string? release, bool expected) =>
        Assert.Equal(expected, ProgramRules.IsListed(name, uninstaller, system, parent, release));

    [Theory]
    [InlineData("Microsoft Edge", true)]
    [InlineData("Microsoft Edge WebView2 Runtime", true)]
    [InlineData("Microsoft Update Health Tools", true)]
    [InlineData("Windows Driver Package - Intel (Net) 01/01/2026", true)]
    [InlineData("Microsoft Office", false)]
    [InlineData("Edge Browser Helper", false)]
    public void Protected_AreWindowsPartsAndWhatOthersNeed(string name, bool expected) =>
        Assert.Equal(expected, Program(name).IsProtected);

    [Theory]
    [InlineData("Microsoft Visual C++ 2015-2022 Redistributable (x64) - 14.40.33810", true)]
    [InlineData("Microsoft .NET Runtime - 10.0.0 (x64)", true)]
    [InlineData("Microsoft Windows Desktop Runtime - 10.0.0 (x64)", true)]
    [InlineData("Java 8 Update 451", true)]
    [InlineData("JavaScript Editor", false)]
    [InlineData("7-Zip 24.09 (x64)", false)]
    public void SharedRuntimes_GetAWarning(string name, bool expected)
    {
        Assert.Equal(expected, ProgramRules.IsSharedRuntime(Program(name)));
        Assert.Equal(expected, ProgramNotes.For(Program(name)).Count == 1);
    }

    [Theory]
    [InlineData("20261209", 2026, 12, 9)]
    [InlineData(" 20240101 ", 2024, 1, 1)]
    public void InstallDate_IsReadAsWindowsWritesIt(string value, int year, int month, int day) =>
        Assert.Equal(new DateOnly(year, month, day), ProgramRules.ParseInstallDate(value));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026-12-09")]
    [InlineData("20261399")]
    public void InstallDate_NotADate_IsNull(string? value) =>
        Assert.Null(ProgramRules.ParseInstallDate(value));

    [Theory]
    [InlineData(null, "")]
    [InlineData(0L, "")]
    [InlineData(850L, "850 KB")]
    [InlineData(122880L, "120 MB")]
    [InlineData(1468006L, "1.4 GB")]
    public void Size_IsReadable(long? kilobytes, string expected) =>
        Assert.Equal(expected, ProgramNotes.Size(kilobytes, System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public void Ids_ShowWhereTheProgramIsListed()
    {
        Assert.Equal("HKLM:Tool", InstalledProgram.MakeId(ProgramScope.Machine, "Tool"));
        Assert.Equal("HKLM32:Tool", InstalledProgram.MakeId(ProgramScope.Machine32, "Tool"));
        Assert.Equal("HKCU:Tool", InstalledProgram.MakeId(ProgramScope.User, "Tool"));
        var program = Program();
        Assert.Same(program, new ProgramList([program], []).Find(" hklm:tool "));
        Assert.Null(new ProgramList([program], []).Find("HKCU:Tool"));
    }

    [Fact]
    public void OnlyMachineWidePrograms_NeedAdministratorRights()
    {
        Assert.True(Program(scope: ProgramScope.Machine).IsMachineWide);
        Assert.True(Program(scope: ProgramScope.Machine32).IsMachineWide);
        Assert.False(Program(scope: ProgramScope.User).IsMachineWide);
    }
}
