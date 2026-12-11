using System.Globalization;
using Vetrino.Core.Profiles;

namespace Vetrino.Core.Tests.Profiles;

public sealed class ProfileRowTests
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    private static UserProfile Profile(
        string sid = "S-1-5-21-1-2-3-1001",
        string account = @"PC\Ada",
        string path = @"C:\Users\Ada",
        long? size = 1_048_576,
        bool complete = true,
        DateTime? lastUse = null,
        bool signedIn = false,
        bool current = false,
        bool exists = true) =>
        new(sid, account, path, size, complete, lastUse, signedIn, current, exists);

    [Fact]
    public void Build_LeavesOutServiceProfilesAndPutsTheBiggestFirst()
    {
        var list = new ProfileList(
        [
            Profile(account: "PC\\Small", path: @"C:\Users\Small", size: 10),
            Profile(sid: "S-1-5-18", account: @"NT AUTHORITY\SYSTEM", path: @"C:\Windows\system32\config\systemprofile", size: 999_999),
            Profile(sid: "S-1-5-21-1-2-3-1002", account: "PC\\Big", path: @"C:\Users\Big", size: 5_000_000),
        ],
        []);

        var rows = ProfileRow.Build(list, En);

        Assert.Equal(["PC\\Big", "PC\\Small"], rows.Select(r => r.Account));
    }

    [Fact]
    public void Size_IsShownAsWindowsShowsIt() =>
        Assert.Equal("1 MB", ProfileRow.For(Profile(size: 1_048_576), En).SizeText);

    [Fact]
    public void Size_NotMeasuredYet_SaysSoWhileMeasuring()
    {
        Assert.Equal("Measuring…", ProfileRow.For(Profile(size: null), En, measuring: true).SizeText);
        Assert.Equal("1 MB", ProfileRow.For(Profile(size: 1_048_576), En, measuring: true).SizeText);
        Assert.Equal(string.Empty, ProfileRow.For(Profile(size: null, exists: false), En, measuring: true).SizeText);
        Assert.Equal(string.Empty, ProfileRow.For(Profile(size: null), En).SizeText);
    }

    [Fact]
    public void Size_OfAnIncompleteReadIsMarkedAtLeast() =>
        Assert.Equal("at least 1 MB", ProfileRow.For(Profile(size: 1_048_576, complete: false), En).SizeText);

    [Fact]
    public void Size_NotMeasuredIsEmpty() =>
        Assert.Equal(string.Empty, ProfileRow.For(Profile(size: null), En).SizeText);

    [Fact]
    public void LastUsed_ShowsTheDate()
    {
        var moment = new DateTime(2026, 11, 28, 18, 42, 0);
        var row = ProfileRow.For(Profile(lastUse: moment), En);

        Assert.Equal(moment.ToString("g", En), row.LastUsedText);
        Assert.Contains("2026", row.LastUsedText, StringComparison.Ordinal);
        Assert.Equal(moment, row.LastUsedSort);
    }

    [Fact]
    public void LastUsed_UnknownSaysSo() =>
        Assert.Equal("Unknown", ProfileRow.For(Profile(lastUse: null), En).LastUsedText);

    [Fact]
    public void LastUsed_OfASignedInUserIsSignedIn() =>
        Assert.Equal("Signed in now", ProfileRow.For(Profile(signedIn: true), En).LastUsedText);

    [Fact]
    public void Status_NamesTheCurrentUser() =>
        Assert.Equal("You (signed in)", ProfileRow.For(Profile(signedIn: true, current: true), En).Status);

    [Fact]
    public void Status_ListsEveryNoteInOrder()
    {
        var row = ProfileRow.For(Profile(sid: "S-1-5-21-1-2-3-1003.bak", account: string.Empty, path: @"C:\Users\Old", exists: false), En);

        Assert.Equal("Folder not found; Temporary profile left by Windows; Account not found by Windows", row.Status);
    }

    [Fact]
    public void Status_OfAnOrdinaryProfileIsEmpty() =>
        Assert.Equal(string.Empty, ProfileRow.For(Profile(), En).Status);

    [Fact]
    public void DisplayName_FallsBackToTheFolderNameThenTheSid()
    {
        Assert.Equal("Old", Profile(account: string.Empty, path: @"C:\Users\Old").DisplayName);
        Assert.Equal("S-1-5-21-1-2-3-1001", Profile(account: string.Empty, path: string.Empty).DisplayName);
    }

    [Fact]
    public void TotalBytes_CountsOnlyPeople()
    {
        var list = new ProfileList(
        [
            Profile(size: 100),
            Profile(sid: "S-1-5-19", size: 900),
            Profile(sid: "S-1-5-21-1-2-3-1002", size: null),
        ],
        []);

        Assert.Equal(100, list.TotalBytes);
    }
}
