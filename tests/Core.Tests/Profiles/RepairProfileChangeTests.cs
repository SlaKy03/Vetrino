using Vetrino.Core.Profiles;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;

namespace Vetrino.Core.Tests.Profiles;

public sealed class RepairProfileChangeTests : IDisposable
{
    private const string Sid = "S-1-5-21-1-2-3-1001";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoProfileRepair", Guid.NewGuid().ToString("N"));
    private readonly string _users;
    private readonly string _folder;
    private readonly BackupStore _backups;

    public RepairProfileChangeTests()
    {
        _users = Path.Combine(_root, "Users");
        _folder = Path.Combine(_users, "ada");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "NTUSER.DAT"), string.Empty);
        _backups = new BackupStore(Path.Combine(_root, "Backups"));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private UserProfile Leftover() => FakeProfiles.Profile(sid: Sid + ".bak", path: _folder);

    private FakeProfiles Source(bool signedIn = false) =>
        new FakeProfiles { ProfilesDirectory = _users }.Add(FakeProfiles.Profile(sid: Sid, path: Path.Combine(_users, "TEMP"), signedIn: signedIn));

    private IChange Change(FakeProfiles source, FakeProfileKeys keys, bool administrator = true, bool windows = true) =>
        new ProfilePlanner(source, source, new RepairEnvironment { IsWindows = windows, IsAdministrator = administrator }, keys: keys)
            .PlanRepair([Leftover()], _backups).Changes.Single();

    private FakeProfileKeys TypicalKeys() =>
        new FakeProfileKeys().Add(Sid + ".bak", _folder, state: 0).Add(Sid, Path.Combine(_users, "TEMP"), state: 0x4);

    [Fact]
    public void Check_OfALeftoverWithItsFolderIsReady() =>
        Assert.True(Change(Source(), TypicalKeys()).Check().IsReady);

    [Fact]
    public void Check_WithoutATemporaryEntryIsReadyToo() =>
        Assert.True(Change(Source(), new FakeProfileKeys().Add(Sid + ".bak", _folder)).Check().IsReady);

    [Fact]
    public void Check_BlocksWithoutAdministratorRights() =>
        Assert.Equal(ChangeOutcome.Blocked, Change(Source(), TypicalKeys(), administrator: false).Check().SkipOutcome);

    [Fact]
    public void Check_BlocksOutsideWindows() =>
        Assert.Equal(ChangeOutcome.Blocked, Change(Source(), TypicalKeys(), windows: false).Check().SkipOutcome);

    [Fact]
    public void Check_BlocksWhileTheUserIsSignedIn() =>
        Assert.Equal(ChangeOutcome.Blocked, Change(Source(signedIn: true), TypicalKeys()).Check().SkipOutcome);

    [Fact]
    public void Check_BlocksWhenTheFolderIsGone()
    {
        Directory.Delete(_folder, recursive: true);

        Assert.Equal(ChangeOutcome.Blocked, Change(Source(), TypicalKeys()).Check().SkipOutcome);
    }

    [Fact]
    public void Check_BlocksWhenTheFolderHasNoSettingsFile()
    {
        File.Delete(Path.Combine(_folder, "NTUSER.DAT"));

        Assert.Equal(ChangeOutcome.Blocked, Change(Source(), TypicalKeys()).Check().SkipOutcome);
    }

    [Fact]
    public void Check_BlocksWhenTheAccountHasAnotherWorkingProfile()
    {
        // An old .bak entry next to the profile the user works in today.
        var today = Path.Combine(_users, "ada.CONTOSO");
        Directory.CreateDirectory(today);
        var keys = new FakeProfileKeys().Add(Sid + ".bak", _folder, state: 0).Add(Sid, today, state: 0);

        var check = Change(Source(), keys).Check();

        Assert.Equal(ChangeOutcome.Blocked, check.SkipOutcome);
        Assert.Contains(today, check.Reason, StringComparison.Ordinal);
        Assert.Empty(keys.Calls);
    }

    [Theory]
    [InlineData("TEMP")]
    [InlineData("temp.CONTOSO")]
    [InlineData("TEMP.CONTOSO.000")]
    public void Check_AcceptsATemporaryFolderThatIsStillThere(string name)
    {
        var temporary = Path.Combine(_users, name);
        Directory.CreateDirectory(temporary);
        var keys = new FakeProfileKeys().Add(Sid + ".bak", _folder, state: 0).Add(Sid, temporary, state: 0);

        Assert.True(Change(Source(), keys).Check().IsReady);
    }

    [Fact]
    public void Check_DoesNotTakeAFolderThatOnlyStartsWithTempForATemporaryOne()
    {
        var today = Path.Combine(_users, "Templeton");
        Directory.CreateDirectory(today);
        var keys = new FakeProfileKeys().Add(Sid + ".bak", _folder, state: 0).Add(Sid, today, state: 0);

        Assert.Equal(ChangeOutcome.Blocked, Change(Source(), keys).Check().SkipOutcome);
    }

    [Fact]
    public void Check_BlocksATemporaryLookingFolderOutsideTheProfilesFolder()
    {
        var elsewhere = Path.Combine(_root, "Elsewhere", "TEMP");
        Directory.CreateDirectory(elsewhere);
        var keys = new FakeProfileKeys().Add(Sid + ".bak", _folder, state: 0).Add(Sid, elsewhere, state: 0);

        Assert.Equal(ChangeOutcome.Blocked, Change(Source(), keys).Check().SkipOutcome);
    }

    [Fact]
    public void Check_AcceptsACurrentEntryThatPointsToTheSameFolder()
    {
        var keys = new FakeProfileKeys().Add(Sid + ".bak", _folder, state: 0).Add(Sid, _folder, state: 0);

        Assert.True(Change(Source(), keys).Check().IsReady);
    }

    [Fact]
    public void Check_BlocksAFolderOutsideTheProfilesFolder()
    {
        var elsewhere = Path.Combine(_root, "Elsewhere", "ada");
        Directory.CreateDirectory(elsewhere);
        var keys = new FakeProfileKeys().Add(Sid + ".bak", elsewhere);

        Assert.Equal(ChangeOutcome.Blocked, Change(Source(), keys).Check().SkipOutcome);
    }

    [Fact]
    public void Check_OfAnEntryThatIsNotLeftoverIsBlocked()
    {
        var change = new ProfilePlanner(Source(), Source(), new RepairEnvironment { IsWindows = true, IsAdministrator = true }, keys: TypicalKeys())
            .PlanRepair([FakeProfiles.Profile(sid: Sid, path: _folder)], _backups).Changes.Single();

        Assert.Equal(ChangeOutcome.Blocked, change.Check().SkipOutcome);
    }

    [Fact]
    public void Check_OfAnEntryThatIsGoneIsNotFound() =>
        Assert.Equal(ChangeOutcome.NotFound, Change(Source(), new FakeProfileKeys()).Check().SkipOutcome);

    [Fact]
    public void Apply_SavesBothEntriesThenRestoresTheOldOne()
    {
        var keys = TypicalKeys();

        var detail = Change(Source(), keys).Apply();

        Assert.Equal(
            [$"export {Sid}.bak", $"export {Sid}", $"delete {Sid}", $"rename {Sid}.bak {Sid}", $"reset {Sid}"],
            keys.Calls);
        Assert.Equal(2, keys.Exported.Count);
        Assert.All(keys.Exported, file => Assert.True(File.Exists(file)));
        var restored = Assert.Single(keys.ReadKeys());
        Assert.Equal(Sid, restored.Name);
        Assert.Equal(_folder, restored.Path);
        Assert.Equal(0, restored.State);
        Assert.Contains(keys.Exported[0], detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_WithoutATemporaryEntryOnlyRenames()
    {
        var keys = new FakeProfileKeys().Add(Sid + ".bak", _folder, state: 0);

        Change(Source(), keys).Apply();

        Assert.Equal([$"export {Sid}.bak", $"rename {Sid}.bak {Sid}", $"reset {Sid}"], keys.Calls);
    }

    [Fact]
    public void Apply_NeverTouchesTheProfileFolder()
    {
        File.WriteAllText(Path.Combine(_folder, "keep.txt"), "x");

        Change(Source(), TypicalKeys()).Apply();

        Assert.True(File.Exists(Path.Combine(_folder, "keep.txt")));
    }

    [Fact]
    public void Apply_FailsWhenTheStateIsNotKept()
    {
        // The entry Windows left has a State that is not 0, and the reset does not stick.
        var keys = new FakeProfileKeys().Add(Sid + ".bak", _folder, state: 0x104);
        keys.IgnoreReset = true;

        Assert.Throws<InvalidOperationException>(() => Change(Source(), keys).Apply());
    }

    [Fact]
    public void Change_IsARepairProfile() =>
        Assert.Equal(ChangeKind.RepairProfile, Change(Source(), TypicalKeys()).Kind);
}
