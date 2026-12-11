using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;

namespace Vetrino.Core.Tests.Safety;

public sealed class BackupStoreRetentionTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private string Day(string directory, int daysAgo, int bytes)
    {
        var folder = Path.Combine(directory, DateOnly.FromDateTime(Now.UtcDateTime).AddDays(-daysAgo).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "a.zip"), new byte[bytes]);
        return folder;
    }

    [Fact]
    public void KeepDays_DefaultsToSeven() =>
        Assert.Equal(7, new BackupStore(_temp.Combine("B"), new FixedTime()).KeepDays);

    [Fact]
    public void KeepDays_MustBeAtLeastOne() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new BackupStore(_temp.Combine("B"), new FixedTime(), keepDays: 0));

    [Theory]
    [InlineData(3, 4, true)]
    [InlineData(3, 3, false)]
    [InlineData(30, 10, false)]
    [InlineData(30, 31, true)]
    public void IsOld_FollowsTheChosenDays(int keep, int daysAgo, bool expected)
    {
        var store = new BackupStore(_temp.Combine("B"), new FixedTime(), keep);

        Assert.Equal(expected, store.IsOld(DateOnly.FromDateTime(Now.UtcDateTime).AddDays(-daysAgo)));
    }

    [Fact]
    public void Summary_CountsEverythingAndWhatHasExpired()
    {
        var directory = _temp.Combine("B");
        Day(directory, 1, 100);
        Day(directory, 5, 200);
        Day(directory, 20, 400);

        var three = new BackupStore(directory, new FixedTime(), 3).Summary();
        var thirty = new BackupStore(directory, new FixedTime(), 30).Summary();

        Assert.Equal((700L, 3, 600L, 2, 3), (three.Bytes, three.Days, three.ExpiredBytes, three.ExpiredDays, three.KeepDays));
        Assert.Equal((700L, 3, 0L, 0, 30), (thirty.Bytes, thirty.Days, thirty.ExpiredBytes, thirty.ExpiredDays, thirty.KeepDays));
        Assert.Equal(directory, three.Folder);
    }

    [Fact]
    public void Summary_NoFolderYet_IsEmpty()
    {
        var summary = new BackupStore(_temp.Combine("None"), new FixedTime()).Summary();

        Assert.Equal((0L, 0, 0L, 0), (summary.Bytes, summary.Days, summary.ExpiredBytes, summary.ExpiredDays));
    }

    [Fact]
    public void RemoveDay_UsesTheChosenDays()
    {
        var directory = _temp.Combine("B");
        var fiveDaysOld = Day(directory, 5, 10);

        var strict = new BackupStore(directory, new FixedTime(), 3).RemoveDay(fiveDaysOld).Check();
        var relaxed = new BackupStore(directory, new FixedTime(), 30).RemoveDay(fiveDaysOld).Check();

        Assert.True(strict.IsReady);
        Assert.Equal(ChangeOutcome.Blocked, relaxed.SkipOutcome);
    }
}
