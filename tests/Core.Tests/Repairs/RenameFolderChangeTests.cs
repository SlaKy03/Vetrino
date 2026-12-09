using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Tests.Repairs;

public sealed class RenameFolderChangeTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 20, 30, 0, TimeSpan.Zero);

    private RepairFixture? _fixture;

    public void Dispose() => _fixture?.Dispose();

    private RenameFolderChange Create(string relative, bool administrator = true, bool createFolder = true)
    {
        _fixture = new RepairFixture(administrator, time: new FixedTime(Now));
        var path = _fixture.Temp.Combine(relative);
        if (createFolder)
        {
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path, "data.edb"), "data");
        }

        return new RenameFolderChange(path, _fixture.Environment, new FixedTime(Now));
    }

    [Fact]
    public void Apply_RenamesTheFolderAndKeepsItsContent()
    {
        var change = Create(@"Windows\SoftwareDistribution");
        Assert.True(change.Check().IsReady);

        var detail = change.Apply();

        Assert.False(Directory.Exists(change.Target));
        Assert.True(File.Exists(change.Target + @".bak\data.edb"));
        Assert.Contains(".bak", detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_WhenTheBackupNameIsTaken_AddsTheTime()
    {
        var change = Create(@"Windows\System32\catroot2");
        Directory.CreateDirectory(change.Target + ".bak");

        change.Apply();

        Assert.True(Directory.Exists(change.Target + ".bak-" + Now.ToLocalTime().ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture)));
        Assert.True(Directory.Exists(change.Target + ".bak"));
    }

    [Fact]
    public void Check_RefusesAnyOtherFolder()
    {
        var change = Create(@"Windows\System32\drivers");

        var check = change.Check();

        Assert.Equal(ChangeOutcome.Blocked, check.SkipOutcome);
        Assert.True(Directory.Exists(change.Target));
    }

    [Fact]
    public void Check_RefusesWithoutAdministratorRights()
    {
        var change = Create(@"Windows\SoftwareDistribution", administrator: false);

        Assert.Equal(ChangeOutcome.Blocked, change.Check().SkipOutcome);
    }

    [Fact]
    public void Check_NotFoundWhenTheFolderIsMissing()
    {
        var change = Create(@"Windows\SoftwareDistribution", createFolder: false);

        Assert.Equal(ChangeOutcome.NotFound, change.Check().SkipOutcome);
    }
}
