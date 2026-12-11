using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Tests.Safety;

public class SubstDriveTests
{
    // S: is a subst drive for C:\Windows, T: one for S:\System32, N: one for a network share; C: is a real disk.
    private static string? Device(string drive) => drive.ToUpperInvariant() switch
    {
        "C:" => @"\Device\HarddiskVolume3",
        "S:" => @"\??\C:\Windows",
        "T:" => @"\??\S:\System32",
        "N:" => @"\??\UNC\server\share",
        "L:" => @"\??\L:\Loop",
        _ => null,
    };

    [Theory]
    [InlineData(@"C:\Windows\Temp", @"C:\Windows\Temp")]
    [InlineData(@"S:\", @"C:\Windows")]
    [InlineData(@"S:\System32\drivers", @"C:\Windows\System32\drivers")]
    [InlineData(@"s:\Temp\a.tmp", @"C:\Windows\Temp\a.tmp")]
    [InlineData(@"T:\config", @"C:\Windows\System32\config")]
    [InlineData(@"D:\Data", @"D:\Data")]
    public void ASubstDriveIsReplacedByTheFolderItStandsFor(string path, string expected)
    {
        Assert.Equal(expected, PathRules.FollowSubst(path, Device));
    }

    [Theory]
    [InlineData(@"N:\folder")]
    [InlineData(@"L:\folder")]
    public void ASubstDriveForSomethingThatIsNotALocalFolder_IsRefused(string path)
    {
        Assert.Null(PathRules.FollowSubst(path, Device));
    }
}
