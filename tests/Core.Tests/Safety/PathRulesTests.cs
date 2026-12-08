using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Tests.Safety;

public class PathRulesTests
{
    [Theory]
    [InlineData(@"C:\Temp\file.txt", @"C:\Temp\file.txt")]
    [InlineData(@"c:\temp\", @"c:\temp")]
    [InlineData(@"C:\Temp\\Sub\..\file.txt", @"C:\Temp\file.txt")]
    [InlineData(@"C:/Temp/file.txt", @"C:\Temp\file.txt")]
    [InlineData(@"C:\", @"C:\")]
    public void Normalize_ReturnsCanonicalPath(string input, string expected)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths");

        Assert.Equal(expected, PathRules.Normalize(input, out var reason));
        Assert.Null(reason);
    }

    [Fact]
    public void Normalize_DotDotCannotEscapeIntoAProtectedFolder()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths");

        Assert.Equal(@"C:\Windows", PathRules.Normalize(@"C:\Temp\..\Windows", out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"Temp\file.txt")]
    [InlineData(@"\Temp\file.txt")]
    [InlineData(@"C:Temp")]
    [InlineData(@"\\server\share\file.txt")]
    [InlineData(@"\\?\C:\Windows")]
    [InlineData(@"\\.\PhysicalDrive0")]
    [InlineData(@"C:\Temp\*.txt")]
    [InlineData(@"C:\Temp\file?.txt")]
    [InlineData(@"C:\Temp\file.txt:stream")]
    public void Normalize_RefusesUnsafeForms(string input)
    {
        Assert.Null(PathRules.Normalize(input, out var reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Theory]
    [InlineData(@"C:\NOSUCH~1")]
    [InlineData(@"C:\Users\NOSUCH~1.CON\Documents")]
    public void Normalize_RefusesShortNamesThatCannotBeExpanded(string input)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths");

        Assert.Null(PathRules.Normalize(input, out var reason));
        Assert.Contains("8.3", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Normalize_ExpandsExistingShortNames()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths");

        var temp = Path.GetTempPath();
        var expected = PathRules.Normalize(temp, out _);

        Assert.NotNull(expected);
        Assert.DoesNotContain("~", expected, StringComparison.Ordinal);
        Assert.Equal(Path.Combine(expected, "new-file.txt"), PathRules.Normalize(Path.Combine(temp, "new-file.txt"), out _));
    }

    [Theory]
    [InlineData(@"C:\A\B", @"C:\A", true)]
    [InlineData(@"C:\a\b", @"C:\A", true)]
    [InlineData(@"C:\A", @"C:\A", false)]
    [InlineData(@"C:\AB", @"C:\A", false)]
    [InlineData(@"C:\A\B", @"C:\", true)]
    [InlineData(@"D:\A\B", @"C:\A", false)]
    public void IsInside_ComparesWholeFolderNames(string path, string root, bool expected)
    {
        Assert.Equal(expected, PathRules.IsInside(path, root));
    }

    [Fact]
    public void IsSameOrInside_IgnoresCase()
    {
        Assert.True(PathRules.IsSameOrInside(@"c:\windows", @"C:\Windows"));
    }
}
