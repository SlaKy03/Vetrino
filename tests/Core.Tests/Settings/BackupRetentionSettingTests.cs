using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Settings;

namespace Vetrino.Core.Tests.Settings;

public class BackupRetentionSettingTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "vetrino-retention-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private string FilePath => Path.Combine(_folder, "sub", "backup-days.txt");

    [Fact]
    public void PathIn_IsInTheDataFolder() =>
        Assert.Equal(Path.Combine("data", "backup-days.txt"), BackupRetentionSetting.PathIn("data"));

    [Fact]
    public void Load_MissingFile_IsTheDefault() =>
        Assert.Equal(BackupStore.DefaultKeepDays, BackupRetentionSetting.Load(FilePath));

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(30)]
    public void SaveThenLoad_ReturnsTheSameDays(int days)
    {
        Assert.True(BackupRetentionSetting.Save(days, FilePath));

        Assert.Equal(days, BackupRetentionSetting.Load(FilePath));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(365)]
    public void Save_RefusesADaysNumberThatIsNotOneOfTheChoices(int days)
    {
        Assert.False(BackupRetentionSetting.Save(days, FilePath));
        Assert.False(File.Exists(FilePath));
    }

    [Theory]
    [InlineData("")]
    [InlineData("many")]
    [InlineData("5")]
    [InlineData("-3")]
    public void Load_InvalidContent_IsTheDefault(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);

        Assert.Equal(BackupStore.DefaultKeepDays, BackupRetentionSetting.Load(FilePath));
    }

    [Fact]
    public void Load_IgnoresSurroundingSpace()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, " 30\r\n");

        Assert.Equal(30, BackupRetentionSetting.Load(FilePath));
    }
}
