using Vetrino.Core.Settings;

namespace Vetrino.Core.Tests.Settings;

public class ThemeSettingTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "vetrino-theme-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private string FilePath => Path.Combine(_folder, "sub", "theme.txt");

    [Fact]
    public void DefaultPath_IsAFullPathInVetrinosDataFolder()
    {
        Assert.True(Path.IsPathFullyQualified(ThemeSetting.DefaultPath));
        Assert.Equal(Vetrino.Core.Safety.SafetyServices.DefaultDataDirectory, Path.GetDirectoryName(ThemeSetting.DefaultPath));
    }

    [Fact]
    public void Load_MissingFile_FollowsWindows() =>
        Assert.Equal(ThemeChoice.System, ThemeSetting.Load(FilePath));

    [Theory]
    [InlineData(ThemeChoice.System)]
    [InlineData(ThemeChoice.Light)]
    [InlineData(ThemeChoice.Dark)]
    public void SaveThenLoad_ReturnsTheSameMode(ThemeChoice mode)
    {
        Assert.True(ThemeSetting.Save(mode, FilePath));

        Assert.Equal(mode, ThemeSetting.Load(FilePath));
    }

    [Theory]
    [InlineData("")]
    [InlineData("purple")]
    [InlineData("42")]
    public void Load_InvalidContent_FollowsWindows(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);

        Assert.Equal(ThemeChoice.System, ThemeSetting.Load(FilePath));
    }

    [Fact]
    public void Load_IgnoresCaseAndSurroundingSpace()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "  dark\r\n");

        Assert.Equal(ThemeChoice.Dark, ThemeSetting.Load(FilePath));
    }
}
