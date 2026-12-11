using Vetrino.Core.Repairs;

namespace Vetrino.Core.Tests.Repairs;

public sealed class RepairEnvironmentTests
{
    private static readonly string Windows = Path.Combine(Path.GetTempPath(), "Windows");

    private static readonly RepairEnvironment Environment = new()
    {
        WindowsDirectory = Windows,
        SystemDirectory = Path.Combine(Windows, "System32"),
    };

    [Fact]
    public void ExplorerPath_IsInsideTheWindowsFolder() =>
        Assert.Equal(Path.Combine(Windows, "explorer.exe"), Environment.ExplorerPath);

    [Fact]
    public void SystemToolPath_IsInsideTheSystemFolder() =>
        Assert.Equal(Path.Combine(Windows, "System32", "perfmon.exe"), Environment.SystemToolPath("perfmon.exe"));

    [Theory]
    [InlineData(@"..\perfmon.exe")]
    [InlineData("sub/perfmon.exe")]
    [InlineData(@"D:perfmon.exe")]
    [InlineData(" ")]
    public void SystemToolPath_RefusesAnythingButAFileName(string name) =>
        Assert.ThrowsAny<ArgumentException>(() => Environment.SystemToolPath(name));

    [Fact]
    public void ToolPaths_AreRefusedWhenTheWindowsFolderIsNotKnown()
    {
        var unknown = new RepairEnvironment();

        Assert.Throws<InvalidOperationException>(() => unknown.ExplorerPath);
        Assert.Throws<InvalidOperationException>(() => unknown.SystemToolPath("perfmon.exe"));
    }

    [Fact]
    public void ToolPaths_AreNeverLeftAsABareName()
    {
        var relative = new RepairEnvironment { WindowsDirectory = "Windows", SystemDirectory = "System32" };

        Assert.Throws<InvalidOperationException>(() => relative.ExplorerPath);
        Assert.Throws<InvalidOperationException>(() => relative.SystemToolPath("perfmon.exe"));
    }
}
