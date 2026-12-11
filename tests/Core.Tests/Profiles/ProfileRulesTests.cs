using Vetrino.Core.Profiles;

namespace Vetrino.Core.Tests.Profiles;

public sealed class ProfileRulesTests
{
    [Theory]
    [InlineData("S-1-5-18", true)]
    [InlineData("S-1-5-19", true)]
    [InlineData("S-1-5-20", true)]
    [InlineData("S-1-5-21-1-2-3-1001", false)]
    [InlineData("S-1-5-21-1-2-3-500", false)]
    public void ServiceProfiles_AreTheThreeWindowsServiceAccounts(string sid, bool expected) =>
        Assert.Equal(expected, ProfileRules.IsServiceSid(sid));

    [Theory]
    [InlineData("S-1-5-21-1-2-3-1001.bak", true)]
    [InlineData("S-1-5-21-1-2-3-1001", false)]
    public void LeftoverProfiles_EndInBak(string sid, bool expected) =>
        Assert.Equal(expected, ProfileRules.IsLeftoverSid(sid));

    [Fact]
    public void FromFileTime_JoinsTheTwoHalves()
    {
        var moment = new DateTime(2026, 11, 28, 18, 42, 0, DateTimeKind.Utc);
        var ticks = moment.ToFileTimeUtc();

        var result = ProfileRules.FromFileTime((uint)(ticks >> 32), (uint)(ticks & 0xFFFFFFFF));

        Assert.Equal(moment, result!.Value.ToUniversalTime());
    }

    [Fact]
    public void FromFileTime_IsNullWhenNotSet() => Assert.Null(ProfileRules.FromFileTime(0, 0));

    [Fact]
    public void FromFileTime_IsNullWhenOutOfRange() => Assert.Null(ProfileRules.FromFileTime(uint.MaxValue, uint.MaxValue));

    [Fact]
    public void Latest_IgnoresMissingTimes()
    {
        var early = new DateTime(2026, 1, 1);
        var late = new DateTime(2026, 6, 1);

        Assert.Equal(late, ProfileRules.Latest(early, late));
        Assert.Equal(late, ProfileRules.Latest(late, early));
        Assert.Equal(early, ProfileRules.Latest(null, early));
        Assert.Equal(early, ProfileRules.Latest(early, null));
        Assert.Null(ProfileRules.Latest(null, null));
    }
}
