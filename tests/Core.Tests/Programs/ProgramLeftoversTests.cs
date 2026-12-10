using Vetrino.Core.Programs;

namespace Vetrino.Core.Tests.Programs;

public class ProgramLeftoversTests
{
    private static readonly LeftoverRoots Roots = new([@"C:\Program Files", @"C:\Program Files (x86)", @"C:\Users\Ada\AppData\Local\Programs"]);

    private static InstalledProgram Installed(string key, string location, string uninstall = @"""C:\Elsewhere\unins.exe""", string? name = null) =>
        new(InstalledProgram.MakeId(ProgramScope.Machine, key), ProgramScope.Machine, key, name ?? key, "1.0", "Vendor", null, location, null, uninstall, false, false);

    private static IReadOnlyList<string> Find(InstalledProgram removed, IEnumerable<InstalledProgram>? remaining = null, bool exists = true) =>
        ProgramLeftovers.Find(removed, remaining ?? [], Roots, _ => exists);

    [Theory]
    [InlineData(@"C:\Program Files\Tool")]
    [InlineData(@"C:\Program Files\Tool\")]
    [InlineData(@"""C:\Program Files\Tool""")]
    [InlineData(@"c:\program files\tool")]
    [InlineData(@"C:\Program Files (x86)\Vendor\Tool")]
    [InlineData(@"C:\Users\Ada\AppData\Local\Programs\Tool")]
    public void AProgramFolderThatIsStillThere_IsALeftover(string location)
    {
        var found = Find(Installed("Tool", location));

        Assert.Single(found);
        Assert.False(found[0].EndsWith('\\'));
        Assert.DoesNotContain('"', found[0]);
    }

    [Theory]
    [InlineData("")]
    [InlineData(@"C:\Program Files")]
    [InlineData(@"C:\Program Files\")]
    [InlineData(@"C:\Program Files\Vendor\Suite\Tool")]
    [InlineData(@"C:\Windows\Tool")]
    [InlineData(@"C:\Users\Ada\Documents")]
    [InlineData(@"C:\Users\Ada\AppData\Local\Programs")]
    [InlineData(@"D:\Games\Tool")]
    [InlineData(@"Tool")]
    [InlineData(@"C:\Program Files\Tool\..\..\Windows")]
    [InlineData(@"C:\Program Files Extra\Tool")]
    public void AnythingElse_IsNeverALeftover(string location) =>
        Assert.Empty(Find(Installed("Tool", location)));

    [Fact]
    public void AFolderThatIsAlreadyGone_IsNothingToClean() =>
        Assert.Empty(Find(Installed("Tool", @"C:\Program Files\Tool"), exists: false));

    [Theory]
    [InlineData(@"C:\Program Files\Vendor\Tool")]
    [InlineData(@"C:\Program Files\Vendor\Tool\Plugins")]
    [InlineData(@"C:\Program Files\Vendor")]
    public void AFolderAnotherProgramUses_IsKept(string otherLocation)
    {
        var removed = Installed("Tool", @"C:\Program Files\Vendor");
        var other = Installed("Other", otherLocation);

        Assert.Empty(Find(removed, [other]));
    }

    [Fact]
    public void AFolderThatHoldsTheUninstallerOfAnotherProgram_IsKept()
    {
        var removed = Installed("Tool", @"C:\Program Files\Vendor");
        var other = Installed("Other", string.Empty, @"""C:\Program Files\Vendor\Other\unins000.exe""");

        Assert.Empty(Find(removed, [other]));
    }

    [Fact]
    public void ASiblingFolderWithTheSamePrefix_IsNotConfusedWithIt()
    {
        var removed = Installed("Tool", @"C:\Program Files\Tool");
        var other = Installed("Other", @"C:\Program Files\Tool Plus");

        Assert.Single(Find(removed, [other]));
    }

    [Fact]
    public void TheRemovedProgramItself_IsIgnoredWhenStillListed()
    {
        var removed = Installed("Tool", @"C:\Program Files\Tool");

        Assert.Single(Find(removed, [removed]));
    }

    [Fact]
    public void NoRoots_MeansNoLeftovers() =>
        Assert.Empty(ProgramLeftovers.Find(Installed("Tool", @"C:\Program Files\Tool"), [], LeftoverRoots.None, _ => true));
}
