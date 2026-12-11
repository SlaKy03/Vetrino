using Vetrino.Core.Settings;

namespace Vetrino.Core.Tests.Settings;

public class SessionUsersTests
{
    [Theory]
    [InlineData(@"CONTOSO\helpdesk-admin", @"CONTOSO\anna", true)]
    [InlineData(@"PC01\Administrator", @"CONTOSO\anna", true)]
    [InlineData(@"CONTOSO\anna", @"CONTOSO\anna", false)]
    [InlineData(@"contoso\ANNA", @"CONTOSO\anna", false)]
    [InlineData(@"CONTOSO\anna", null, false)]
    [InlineData(@"CONTOSO\anna", "", false)]
    public void IsOtherUser_ComparesTheAccountsIgnoringCase(string process, string? session, bool expected)
    {
        Assert.Equal(expected, new SessionUsers(process, session).IsOtherUser);
    }

    [Fact]
    public void FromSystem_NamesTheAccountOfThisProcess()
    {
        Assert.False(string.IsNullOrWhiteSpace(SessionUsers.FromSystem().ProcessUser));
    }
}
