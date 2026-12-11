using Vetrino.Core.Profiles;
using Vetrino.Core.Repairs;

namespace Vetrino.Cli.Tests;

public sealed class ProfilesCommandTests
{
    private sealed class FakeProfileSource(ProfileList list) : IProfileSource
    {
        public int Reads { get; private set; }

        public ProfileList ReadAll()
        {
            Reads++;
            return list;
        }
    }

    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    private static ProfileList Sample() => new(
    [
        new UserProfile("S-1-5-21-1-2-3-1001", @"PC\Ada", @"C:\Users\Ada", 3L * 1024 * 1024 * 1024, true, new DateTime(2026, 11, 28, 18, 42, 0), false, true, true),
        new UserProfile("S-1-5-21-1-2-3-1002", @"PC\Marco", @"C:\Users\Marco", 1024L * 1024 * 1024, false, null, false, false, true),
        new UserProfile("S-1-5-18", @"NT AUTHORITY\SYSTEM", @"C:\Windows\system32\config\systemprofile", null, true, null, false, false, true),
    ],
    []);

    private int Run(ProfileList list, bool administrator, params string[] args)
    {
        var source = new FakeProfileSource(list);
        return CommandRunner.Run(
            args,
            TextReader.Null,
            _output,
            _error,
            profileReader: () => new ProfileReader(source, new RepairEnvironment { IsWindows = true, IsAdministrator = administrator }));
    }

    [Fact]
    public void Profiles_ListsPeopleWithSizeAndTotal()
    {
        Assert.Equal(CommandRunner.Success, Run(Sample(), administrator: true, "profiles"));

        var text = _output.ToString();
        Assert.Contains("User profiles (2)", text, StringComparison.Ordinal);
        Assert.Contains(@"PC\Ada", text, StringComparison.Ordinal);
        Assert.Contains(@"C:\Users\Marco", text, StringComparison.Ordinal);
        Assert.Contains("at least 1 GB", text, StringComparison.Ordinal);
        Assert.Contains("You (signed in)", text, StringComparison.Ordinal);
        Assert.Contains("2 profiles, 4 GB in total.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("SYSTEM", text, StringComparison.Ordinal);
        Assert.DoesNotContain("only be measured in full", text, StringComparison.Ordinal);
        Assert.Empty(_error.ToString());
    }

    [Fact]
    public void Profiles_WithoutAdministratorRightsSaysSizesCanBeIncomplete()
    {
        Run(Sample(), administrator: false, "profiles");

        Assert.Contains("only be measured in full", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Profiles_WithNothingToListSaysSo()
    {
        Assert.Equal(CommandRunner.Success, Run(ProfileList.Empty, administrator: true, "profiles"));

        Assert.Contains("No user profiles were found.", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Profiles_ReportsProblemsOnTheErrorStream()
    {
        Run(new ProfileList([], ["A profile could not be read: S-1-5-21-x"]), administrator: true, "profiles");

        Assert.Contains("A profile could not be read", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Profiles_TakesNoOptions_SoNothingCanBeDeleted()
    {
        Assert.Equal(CommandRunner.UsageError, Run(Sample(), administrator: true, "profiles", "--apply"));
        Assert.Equal(CommandRunner.UsageError, Run(Sample(), administrator: true, "profiles", "delete"));
        Assert.DoesNotContain("Ada", _output.ToString(), StringComparison.Ordinal);
    }
}
