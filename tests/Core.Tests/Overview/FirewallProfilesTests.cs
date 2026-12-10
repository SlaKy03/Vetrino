using Vetrino.Core.Overview.Windows;

namespace Vetrino.Core.Tests.Overview;

public class FirewallProfilesTests
{
    [Theory]
    [InlineData(null, 1, false)]
    [InlineData(null, 0, true)]
    [InlineData(0, 1, true)]
    [InlineData(1, 0, false)]
    [InlineData(null, null, false)]
    public void APolicyValueWinsOverTheLocalOne(int? policy, int? local, bool off)
    {
        Assert.Equal(off, FirewallProfiles.IsOff(policy, local));
    }

    [Fact]
    public void ThePrivateProfile_HasDifferentKeyNamesLocallyAndInPolicies()
    {
        var (_, localProfile, policyProfile) = Assert.Single(FirewallProfiles.All, p => p.Name == "Private");

        Assert.Equal("StandardProfile", localProfile);
        Assert.Equal("PrivateProfile", policyProfile);
    }
}
