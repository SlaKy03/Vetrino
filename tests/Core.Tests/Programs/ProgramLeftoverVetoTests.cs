using Vetrino.Core.Programs;

namespace Vetrino.Core.Tests.Programs;

/// <summary>The vetoes on leftovers, with paths of the system the tests run on.</summary>
public class ProgramLeftoverVetoTests
{
    private static readonly string ProgramFiles = OperatingSystem.IsWindows() ? @"C:\Program Files" : "/opt/programs";

    private static readonly LeftoverRoots Roots = new([ProgramFiles]);

    private static string In(params string[] parts) => Path.Combine([ProgramFiles, .. parts]);

    private static InstalledProgram Installed(string key, string location, string publisher = "Vendor", string uninstall = "") =>
        new(InstalledProgram.MakeId(ProgramScope.Machine, key), ProgramScope.Machine, key, key, "1.0", publisher, null, location, null, uninstall, true, false);

    private static IReadOnlyList<string> Find(InstalledProgram removed, IEnumerable<InstalledProgram>? remaining = null, params string[] inUse) =>
        ProgramLeftovers.Find(removed, remaining ?? [], Roots, _ => true, new FolderUse(inUse));

    [Fact]
    public void AFolderNothingUses_IsALeftover()
    {
        Assert.Equal([In("Tool")], Find(Installed("Tool", In("Tool")), [], In("Other", "other.exe")));
    }

    [Fact]
    public void AFolderARunningProgramStartsFrom_IsKept()
    {
        Assert.Empty(Find(Installed("Tool", In("Tool")), [], In("Tool", "bin", "helper.exe")));
    }

    [Fact]
    public void AFolderNamedInACommandLineWithQuotesAndArguments_IsKept()
    {
        var command = $"\"{In("Tool", "service.exe")}\" -k run";

        Assert.Empty(Find(Installed("Tool", In("Tool")), [], command));
    }

    [Fact]
    public void AFolderWhoseNameOnlyStartsTheSame_IsNotKeptForIt()
    {
        // "Tool Pro" is another folder, not something inside "Tool".
        Assert.Equal([In("Tool")], Find(Installed("Tool", In("Tool")), [], In("Tool Pro", "pro.exe")));
    }

    [Fact]
    public void AMakersFolderWithAnotherProductThatDoesNotSayWhereItLives_IsKept()
    {
        var removed = Installed("Graphics", In("Maker"), publisher: "Maker Corp");
        var other = Installed("Audio", string.Empty, publisher: "maker corp");

        Assert.Empty(Find(removed, [other]));
    }

    [Fact]
    public void AProductFolderOneLevelDeeper_IsStillALeftoverWhenTheMakerHasOtherProducts()
    {
        var removed = Installed("Graphics", In("Maker", "Graphics"), publisher: "Maker Corp");
        var other = Installed("Audio", string.Empty, publisher: "Maker Corp");

        Assert.Equal([In("Maker", "Graphics")], Find(removed, [other]));
    }

    [Fact]
    public void AnotherMakersProductWithoutALocation_DoesNotKeepTheFolder()
    {
        var removed = Installed("Tool", In("Tool"), publisher: "Maker Corp");
        var other = Installed("Viewer", string.Empty, publisher: "Someone Else");

        Assert.Equal([In("Tool")], Find(removed, [other]));
    }
}
