using Vetrino.Core.Profiles;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Tests.Profiles;

public sealed class DeleteProfileChangeTests
{
    private static ProfilePlanner Planner(FakeProfiles fake, bool administrator = true, bool windows = true) =>
        new(fake, fake, new RepairEnvironment { IsWindows = windows, IsAdministrator = administrator });

    private static ChangeCheck Check(FakeProfiles fake, UserProfile profile, bool administrator = true, bool windows = true) =>
        Planner(fake, administrator, windows).PlanDelete([profile]).Changes.Single().Check();

    [Fact]
    public void Check_OfAnOrdinaryProfileIsReady()
    {
        var profile = FakeProfiles.Profile();
        var fake = new FakeProfiles().Add(profile);

        Assert.True(Check(fake, profile).IsReady);
    }

    [Fact]
    public void Check_BlocksWithoutAdministratorRights()
    {
        var profile = FakeProfiles.Profile();

        var check = Check(new FakeProfiles().Add(profile), profile, administrator: false);

        Assert.Equal(ChangeOutcome.Blocked, check.SkipOutcome);
    }

    [Fact]
    public void Check_BlocksOutsideWindows()
    {
        var profile = FakeProfiles.Profile();

        Assert.Equal(ChangeOutcome.Blocked, Check(new FakeProfiles().Add(profile), profile, windows: false).SkipOutcome);
    }

    [Theory]
    [InlineData("S-1-5-18")]
    [InlineData("S-1-5-19")]
    [InlineData("S-1-5-20")]
    [InlineData("S-1-5-21-1-2-3-1001.bak")]
    public void Check_BlocksServiceAndTemporaryProfiles(string sid)
    {
        var profile = FakeProfiles.Profile(sid: sid);

        Assert.Equal(ChangeOutcome.Blocked, Check(new FakeProfiles().Add(profile), profile).SkipOutcome);
    }

    [Theory]
    [InlineData("S-1-5-21-1-2-3-500", @"PC\Administrator", @"C:\Users\Administrator")]
    [InlineData("S-1-5-21-1-2-3-500", @"PC\renamed", @"C:\Users\renamed")]
    [InlineData("S-1-5-21-1-2-3-501", @"PC\Guest", @"C:\Users\Guest")]
    [InlineData("S-1-5-21-1-2-3-503", @"PC\DefaultAccount", @"C:\Users\DefaultAccount")]
    [InlineData("S-1-5-21-1-2-3-1009", @"PC\defaultuser0", @"C:\Users\defaultuser0")]
    [InlineData("S-1-5-21-1-2-3-1010", "", @"C:\Users\DefaultUser")]
    [InlineData("S-1-5-21-1-2-3-1011", @"DOM\ADMINISTRATOR", @"C:\Users\other")]
    public void Check_BlocksBuiltInAccounts(string sid, string account, string path)
    {
        var profile = FakeProfiles.Profile(sid: sid, account: account, path: path);

        Assert.Equal(ChangeOutcome.Blocked, Check(new FakeProfiles().Add(profile), profile).SkipOutcome);
    }

    [Fact]
    public void Check_AllowsAnOrdinaryUserWhoseNameOnlyContainsAdministrator()
    {
        var profile = FakeProfiles.Profile(sid: "S-1-5-21-1-2-3-1012", account: @"DOM\administrator.old", path: @"C:\Users\administrator.old");

        Assert.True(Check(new FakeProfiles().Add(profile), profile).IsReady);
    }

    [Fact]
    public void Check_BlocksTheCurrentUser()
    {
        // The caller's copy says it is an ordinary profile: what Windows says now is what counts.
        var listed = FakeProfiles.Profile(current: true);
        var fake = new FakeProfiles().Add(listed);

        var check = Check(fake, FakeProfiles.Profile(current: false));

        Assert.Equal(ChangeOutcome.Blocked, check.SkipOutcome);
    }

    [Fact]
    public void Check_BlocksAUserWhoIsSignedIn()
    {
        var fake = new FakeProfiles().Add(FakeProfiles.Profile(signedIn: true));

        Assert.Equal(ChangeOutcome.Blocked, Check(fake, FakeProfiles.Profile()).SkipOutcome);
    }

    [Fact]
    public void Check_OfAProfileThatIsNoLongerListedIsNotFound()
    {
        Assert.Equal(ChangeOutcome.NotFound, Check(new FakeProfiles(), FakeProfiles.Profile()).SkipOutcome);
    }

    [Theory]
    [InlineData(@"C:\Users")]
    [InlineData(@"C:\")]
    [InlineData(@"C:\Windows\System32\config\systemprofile")]
    [InlineData(@"C:\Users\ada\Documents")]
    [InlineData(@"D:\Users\ada")]
    public void Check_BlocksAFolderThatIsNotDirectlyInTheProfilesFolder(string path)
    {
        var profile = FakeProfiles.Profile(path: path);

        Assert.Equal(ChangeOutcome.Blocked, Check(new FakeProfiles().Add(profile), profile).SkipOutcome);
    }

    [Fact]
    public void Check_AcceptsTheFolderIgnoringCaseAndTrailingSlash()
    {
        var profile = FakeProfiles.Profile(path: @"c:\USERS\ada\");
        var fake = new FakeProfiles { ProfilesDirectory = @"C:\Users\" }.Add(profile);

        Assert.True(Check(fake, profile).IsReady);
    }

    [Fact]
    public void Check_BlocksWhenTheProfilesFolderIsUnknown()
    {
        var profile = FakeProfiles.Profile();
        var fake = new FakeProfiles { ProfilesDirectory = null }.Add(profile);

        Assert.Equal(ChangeOutcome.Blocked, Check(fake, profile).SkipOutcome);
    }

    [Fact]
    public void Apply_DeletesThroughWindowsAndChecksItIsGone()
    {
        var profile = FakeProfiles.Profile();
        var fake = new FakeProfiles().Add(profile);
        var change = Planner(fake).PlanDelete([profile]).Changes.Single();

        var detail = change.Apply();

        Assert.Equal([profile.Sid], fake.Deleted);
        Assert.False(string.IsNullOrWhiteSpace(detail));
        Assert.Empty(fake.ReadAll().Profiles);
    }

    [Fact]
    public void Apply_FailsWhenWindowsStillListsTheProfile()
    {
        var profile = FakeProfiles.Profile();
        var fake = new FakeProfiles { KeepAfterDelete = true }.Add(profile);
        var change = Planner(fake).PlanDelete([profile]).Changes.Single();

        Assert.Throws<InvalidOperationException>(() => change.Apply());
    }

    [Fact]
    public void Change_IsADeleteProfileAndNamesTheFolder()
    {
        var profile = FakeProfiles.Profile();
        var change = Planner(new FakeProfiles().Add(profile)).PlanDelete([profile]).Changes.Single();

        Assert.Equal(ChangeKind.DeleteProfile, change.Kind);
        Assert.Contains(@"C:\Users\ada", change.Target, StringComparison.Ordinal);
    }

    [Fact]
    public void FindUnused_OffersOnlyProfilesUnusedForLongEnough()
    {
        var now = new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
        var planner = new ProfilePlanner(
            new FakeProfiles(),
            new FakeProfiles(),
            new RepairEnvironment { IsWindows = true, IsAdministrator = true },
            new FixedTime(now));
        var old = now.UtcDateTime.AddDays(-400);
        var list = new ProfileList(
        [
            FakeProfiles.Profile("S-1-5-21-1-2-3-1", account: @"DOM\old", path: @"C:\Users\old", lastUse: old),
            FakeProfiles.Profile("S-1-5-21-1-2-3-2", account: @"DOM\recent", path: @"C:\Users\recent", lastUse: now.UtcDateTime.AddDays(-10)),
            FakeProfiles.Profile("S-1-5-21-1-2-3-3", account: @"DOM\unknown", path: @"C:\Users\unknown", lastUse: null),
            FakeProfiles.Profile("S-1-5-21-1-2-3-4", account: @"DOM\me", path: @"C:\Users\me", lastUse: old, current: true),
            FakeProfiles.Profile("S-1-5-21-1-2-3-5", account: @"DOM\on", path: @"C:\Users\on", lastUse: old, signedIn: true),
            FakeProfiles.Profile("S-1-5-21-1-2-3-6.bak", account: @"DOM\bak", path: @"C:\Users\bak", lastUse: old),
            FakeProfiles.Profile("S-1-5-21-1-2-3-500", account: @"DOM\Administrator", path: @"C:\Users\Administrator", lastUse: old),
            FakeProfiles.Profile("S-1-5-21-1-2-3-7", account: "", path: @"C:\Users\defaultuser0", lastUse: old),
            FakeProfiles.Profile("S-1-5-18", account: "SYSTEM", path: @"C:\Windows\system32\config\systemprofile", lastUse: old),
        ],
        []);

        var unused = planner.FindUnused(list, 180);

        Assert.Equal(["S-1-5-21-1-2-3-1"], unused.Select(p => p.Sid));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
