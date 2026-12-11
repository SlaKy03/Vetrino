using Vetrino.Core.Profiles;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Logging;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Cli.Tests;

public sealed class ProfilesCommandTests : IDisposable
{
    private sealed class MemoryProfiles : IProfileSource, IProfileRemover
    {
        private readonly List<UserProfile> _profiles;

        public MemoryProfiles(IEnumerable<UserProfile> profiles) => _profiles = [.. profiles];

        public string? ProfilesDirectory { get; init; } = @"C:\Users";

        public List<string> Deleted { get; } = [];

        public ProfileList ReadAll() => new([.. _profiles], []);

        public void Delete(string sid)
        {
            Deleted.Add(sid);
            _profiles.RemoveAll(p => p.Sid == sid);
        }
    }

    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoCliProfiles", Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly SafetyServices _services;
    private readonly MemoryProfiles _profiles;

    public ProfilesCommandTests()
    {
        _services = SafetyServices.Create(Path.Combine(_root, "Data"), new PathEnvironment { WindowsDirectory = Path.Combine(_root, "Windows") }, new NoRegistry());
        _profiles = new MemoryProfiles(
        [
            new UserProfile("S-1-5-21-1-2-3-1001", @"PC\Ada", @"C:\Users\Ada", 3L * 1024 * 1024 * 1024, true, new DateTime(2026, 11, 28, 18, 42, 0), false, true, true),
            new UserProfile("S-1-5-21-1-2-3-1002", @"DOM\marco", @"C:\Users\marco", 1024L * 1024 * 1024, false, null, false, false, true),
            new UserProfile("S-1-5-18", @"NT AUTHORITY\SYSTEM", @"C:\Windows\system32\config\systemprofile", null, true, null, false, false, true),
        ]);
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

    private sealed class MemoryKeys : IProfileKeyStore
    {
        public List<ProfileKey> Keys { get; } = [];

        public List<string> Calls { get; } = [];

        public IReadOnlyList<ProfileKey> ReadKeys() => [.. Keys];

        public void Export(string name, string regFile)
        {
            Calls.Add("export " + name);
            File.WriteAllText(regFile, name);
        }

        public void Delete(string name)
        {
            Calls.Add("delete " + name);
            Keys.RemoveAll(k => k.Name == name);
        }

        public void Rename(string name, string newName)
        {
            Calls.Add($"rename {name} {newName}");
            Keys[Keys.FindIndex(k => k.Name == name)] = Keys.First(k => k.Name == name) with { Name = newName };
        }

        public void ResetState(string name)
        {
            Calls.Add("reset " + name);
            Keys[Keys.FindIndex(k => k.Name == name)] = Keys.First(k => k.Name == name) with { State = 0 };
        }
    }

    private int Run(string typed, bool administrator, params string[] args) => Run(_profiles, new MemoryKeys(), typed, administrator, args);

    private int Run(MemoryProfiles profiles, MemoryKeys keys, string typed, bool administrator, params string[] args) =>
        CommandRunner.Run(
            ["profiles", .. args],
            new StringReader(typed + Environment.NewLine),
            _output,
            _error,
            () => _services,
            profilePlanner: () => new ProfilePlanner(
                profiles,
                profiles,
                new RepairEnvironment { IsWindows = true, IsAdministrator = administrator },
                keys: keys));

    // A profile Windows replaced with a temporary one: the .bak entry holds the real folder.
    private (MemoryProfiles Profiles, MemoryKeys Keys) Leftover()
    {
        var users = Path.Combine(_root, "Users");
        var folder = Path.Combine(users, "ada");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "NTUSER.DAT"), string.Empty);
        var keys = new MemoryKeys();
        keys.Keys.Add(new ProfileKey("S-1-5-21-1-2-3-1001.bak", folder, 0));
        keys.Keys.Add(new ProfileKey("S-1-5-21-1-2-3-1001", Path.Combine(users, "TEMP"), 4));
        var profiles = new MemoryProfiles(
        [
            new UserProfile("S-1-5-21-1-2-3-1001.bak", @"DOM\ada", folder, 100, true, null, false, false, true),
            new UserProfile("S-1-5-21-1-2-3-1001", @"DOM\ada", Path.Combine(users, "TEMP"), 5, true, null, false, false, true),
        ])
        {
            ProfilesDirectory = users,
        };
        return (profiles, keys);
    }

    [Fact]
    public void Profiles_ListsPeopleWithSizeIdAndTotal()
    {
        Assert.Equal(CommandRunner.Success, Run(string.Empty, true));

        var text = _output.ToString();
        Assert.Contains("User profiles (2)", text, StringComparison.Ordinal);
        Assert.Contains(@"PC\Ada", text, StringComparison.Ordinal);
        Assert.Contains("id: S-1-5-21-1-2-3-1002", text, StringComparison.Ordinal);
        Assert.Contains("at least 1 GB", text, StringComparison.Ordinal);
        Assert.Contains("You (signed in)", text, StringComparison.Ordinal);
        Assert.Contains("2 profiles, 4 GB in total.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("SYSTEM", text, StringComparison.Ordinal);
        Assert.Empty(_error.ToString());
    }

    [Fact]
    public void Profiles_WithoutAdministratorRightsSaysSoAfterTheList()
    {
        Run(string.Empty, false);

        Assert.Contains("only be deleted", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Delete_WithoutApply_OnlyShowsThePlan()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "delete", "S-1-5-21-1-2-3-1002"));

        Assert.Empty(_profiles.Deleted);
        Assert.Contains("Simulation", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains(@"C:\Users\marco", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Delete_WithApplyAndYes_DeletesTheProfileAndLogsIt()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "delete", "s-1-5-21-1-2-3-1002", "--apply"));

        Assert.Equal(["S-1-5-21-1-2-3-1002"], _profiles.Deleted);
        Assert.Contains("There is no backup", _output.ToString(), StringComparison.Ordinal);
        Assert.Single(JsonLinesActionLog.ReadFile(_services.Log.FileFor(DateTimeOffset.Now)));
    }

    [Fact]
    public void Delete_WithApplyAndNo_DeletesNothing()
    {
        Run("no", true, "delete", "S-1-5-21-1-2-3-1002", "--apply");

        Assert.Empty(_profiles.Deleted);
    }

    [Fact]
    public void Delete_OfTheCurrentUserIsBlocked()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "delete", "S-1-5-21-1-2-3-1001", "--apply"));

        Assert.Empty(_profiles.Deleted);
    }

    [Fact]
    public void Delete_WithoutAdministratorRightsDeletesNothing()
    {
        Run("yes", false, "delete", "S-1-5-21-1-2-3-1002", "--apply");

        Assert.Empty(_profiles.Deleted);
    }

    [Fact]
    public void Delete_OfAServiceProfileIsAnUnknownId()
    {
        Assert.Equal(CommandRunner.UsageError, Run("yes", true, "delete", "S-1-5-18", "--apply"));

        Assert.Empty(_profiles.Deleted);
        Assert.NotEmpty(_error.ToString());
    }

    [Fact]
    public void Delete_WithoutAnIdIsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run("yes", true, "delete"));
    }

    [Fact]
    public void Profiles_WithAnApplyButNoDeleteIsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run("yes", true, "--apply"));
        Assert.Empty(_profiles.Deleted);
    }

    [Fact]
    public void Profiles_ListSaysHowToRepairALeftoverEntry()
    {
        var (profiles, keys) = Leftover();

        Run(profiles, keys, string.Empty, true);

        Assert.Contains("id: S-1-5-21-1-2-3-1001.bak", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("profiles repair", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Repair_WithoutApply_OnlyShowsThePlan()
    {
        var (profiles, keys) = Leftover();

        Assert.Equal(CommandRunner.Success, Run(profiles, keys, "yes", true, "repair", "S-1-5-21-1-2-3-1001.bak"));

        Assert.Empty(keys.Calls);
        Assert.Contains("Simulation", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Repair_WithApplyAndYes_RestoresTheEntryAndLogsIt()
    {
        var (profiles, keys) = Leftover();

        Assert.Equal(CommandRunner.Success, Run(profiles, keys, "yes", true, "repair", "S-1-5-21-1-2-3-1001.bak", "--apply"));

        Assert.Contains("rename S-1-5-21-1-2-3-1001.bak S-1-5-21-1-2-3-1001", keys.Calls);
        Assert.Contains(keys.Keys, k => k.Name == "S-1-5-21-1-2-3-1001" && k.State == 0);
        Assert.DoesNotContain(keys.Keys, k => k.Name.EndsWith(".bak", StringComparison.Ordinal));
        Assert.Single(JsonLinesActionLog.ReadFile(_services.Log.FileFor(DateTimeOffset.Now)));
    }

    [Fact]
    public void Repair_WithApplyAndNo_ChangesNothing()
    {
        var (profiles, keys) = Leftover();

        Run(profiles, keys, "no", true, "repair", "S-1-5-21-1-2-3-1001.bak", "--apply");

        Assert.Empty(keys.Calls);
    }

    [Fact]
    public void Repair_OfAnOrdinaryProfileIsBlocked()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "repair", "S-1-5-21-1-2-3-1002", "--apply"));

        Assert.Empty(_profiles.Deleted);
        Assert.Contains("Blocked", _output.ToString(), StringComparison.Ordinal);
    }

    private sealed class NoRegistry : IRegistryStore
    {
        public bool KeyExists(RegistryKeyPath key) => false;

        public void Export(RegistryKeyPath key, string regFile) => throw new NotSupportedException();

        public void DeleteTree(RegistryKeyPath key) => throw new NotSupportedException();
    }
}
