using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Logging;
using Vetrino.Core.Safety.Protection;
using Vetrino.Core.Startup;

namespace Vetrino.Cli.Tests;

public sealed class StartupCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoCliStartup", Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly SafetyServices _services;
    private readonly MemoryStartupStore _store = new();

    public StartupCommandTests()
    {
        Directory.CreateDirectory(_root);
        _services = SafetyServices.Create(Path.Combine(_root, "Data"), new PathEnvironment { WindowsDirectory = Path.Combine(_root, "Windows") }, new NoRegistry());
        _store.Add(new StartupEntry("run:HKCU:Chat", StartupKind.RunKey, "Chat", @"""C:\Apps\chat.exe"" --tray", @"HKCU\Run", false, true, "Chat"));
        _store.Add(new StartupEntry("run:HKLM:Audio", StartupKind.RunKey, "Audio", @"C:\Apps\audio.exe", @"HKLM\Run", true, false, "Audio"));
        _store.Add(new StartupEntry("run:HKLM:SecurityHealth", StartupKind.RunKey, "SecurityHealth", @"C:\Windows\system32\SecurityHealthSystray.exe", @"HKLM\Run", true, true, "SecurityHealth"));
        _store.Add(new StartupEntry(@"task:\Vendor\Updater", StartupKind.ScheduledTask, "Updater", @"C:\Apps\updater.exe", @"Task Scheduler, folder \Vendor", true, true, @"\Vendor\Updater"));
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

    private int Run(string typed, bool administrator, params string[] args) =>
        CommandRunner.Run(
            ["startup", .. args],
            new StringReader(typed + Environment.NewLine),
            _output,
            _error,
            () => _services,
            startupPlanner: () => new StartupPlanner(_store, new RepairEnvironment { IsWindows = true, IsAdministrator = administrator }));

    [Fact]
    public void WithoutAVerb_ListsEveryItemWithItsIdStateAndNotes()
    {
        Assert.Equal(CommandRunner.Success, Run(string.Empty, true));

        var text = _output.ToString();
        Assert.Contains("id: run:HKCU:Chat", text, StringComparison.Ordinal);
        Assert.Contains("id: run:HKLM:Audio", text, StringComparison.Ordinal);
        Assert.Contains(@"id: task:\Vendor\Updater", text, StringComparison.Ordinal);
        Assert.Contains("[On] Chat", text, StringComparison.Ordinal);
        Assert.Contains("[Off] Audio", text, StringComparison.Ordinal);
        Assert.Contains("Programs that start with Windows (3)", text, StringComparison.Ordinal);
        Assert.Contains("Scheduled tasks", text, StringComparison.Ordinal);
        Assert.Contains("never changed", text, StringComparison.Ordinal);
        Assert.Contains("security fixes", text, StringComparison.Ordinal);
        Assert.Contains("startup disable", text, StringComparison.Ordinal);
        Assert.DoesNotContain("administrator", text, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_store.Changes);
    }

    [Fact]
    public void WithoutAdministratorRights_TheListSaysWhatNeedsThem()
    {
        Run(string.Empty, false);

        Assert.Contains("administrator", _output.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheListShowsWhatCouldNotBeRead()
    {
        _store.Problems.Add("The scheduled tasks could not be read: denied");

        Run(string.Empty, true);

        Assert.Contains("[!] The scheduled tasks could not be read: denied", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Disable_WithoutApply_OnlyShowsThePlan()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "disable", "run:HKCU:Chat"));

        var text = _output.ToString();
        Assert.Contains("Turn off at startup: Chat", text, StringComparison.Ordinal);
        Assert.Contains("--apply", text, StringComparison.Ordinal);
        Assert.Empty(_store.Changes);
    }

    [Fact]
    public void Disable_WithApplyAndYes_TurnsTheItemsOffAndLogsIt()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "disable", "RUN:hkcu:chat", @"task:\Vendor\Updater", "--apply"));

        Assert.Equal(["off run:HKCU:Chat", @"off task:\Vendor\Updater"], _store.Changes);
        Assert.Contains("Done: 2", _output.ToString(), StringComparison.Ordinal);
        var entries = JsonLinesActionLog.ReadFile(_services.Log.FileFor(DateTimeOffset.Now));
        Assert.Equal(2, entries.Count);
        Assert.All(entries, e => Assert.Equal(ChangeKind.DisableStartupItem, e.Kind));
    }

    [Fact]
    public void Enable_TurnsADisabledItemBackOn()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "enable", "run:HKLM:Audio", "--apply"));

        Assert.Equal(["on run:HKLM:Audio"], _store.Changes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("y")]
    [InlineData("no")]
    public void Apply_WithoutTheFullWord_ChangesNothing(string typed)
    {
        Run(typed, true, "disable", "run:HKCU:Chat", "--apply");

        Assert.Empty(_store.Changes);
        Assert.Contains("Cancelled", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void WindowsSecurity_IsSkippedWithItsReason()
    {
        Assert.Equal(CommandRunner.Success, Run("yes", true, "disable", "run:HKLM:SecurityHealth", "--apply"));

        Assert.Empty(_store.Changes);
        Assert.Contains("Windows security", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutAdministratorRights_MachineWideItemsAreSkipped()
    {
        Run("yes", false, "disable", "run:HKCU:Chat", "run:HKLM:Audio", @"task:\Vendor\Updater", "--apply");

        Assert.Equal(["off run:HKCU:Chat"], _store.Changes);
    }

    [Fact]
    public void AnUnknownId_ChangesNothingEvenForTheKnownOnes()
    {
        Assert.Equal(CommandRunner.UsageError, Run("yes", true, "disable", "run:HKCU:Chat", "run:HKCU:Typo", "--apply"));

        Assert.Empty(_store.Changes);
        Assert.Contains("run:HKCU:Typo", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void AVerbWithoutIds_IsAUsageError()
    {
        Assert.Equal(CommandRunner.UsageError, Run(string.Empty, true, "disable", "--apply"));

        Assert.NotEmpty(_error.ToString());
    }

    [Theory]
    [InlineData("remove", "run:HKCU:Chat")]
    [InlineData("disable", "run:HKCU:Chat", "--now")]
    [InlineData("--apply")]
    public void UnknownWordsAndOptions_AreUsageErrors(params string[] args)
    {
        Assert.Equal(CommandRunner.UsageError, Run("yes", true, args));

        Assert.Empty(_store.Changes);
    }

    [Fact]
    public void TheSameIdTwice_IsChangedOnce()
    {
        Run("yes", true, "disable", "run:HKCU:Chat", "run:hkcu:chat", "--apply");

        Assert.Equal(["off run:HKCU:Chat"], _store.Changes);
    }

    [Fact]
    public void Usage_MentionsTheStartupCommand()
    {
        CommandRunner.Run(["help"], TextReader.Null, _output, _error);

        Assert.Contains("startup [disable|enable", _output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Startup items kept in memory.</summary>
    private sealed class MemoryStartupStore : IStartupStore
    {
        private readonly List<StartupEntry> _entries = [];
        private readonly Dictionary<string, bool> _enabled = new(StringComparer.OrdinalIgnoreCase);

        public List<string> Changes { get; } = [];

        public List<string> Problems { get; } = [];

        public void Add(StartupEntry entry)
        {
            _entries.Add(entry);
            _enabled[entry.Id] = entry.IsEnabled;
        }

        public StartupList ReadAll() => new([.. _entries.Select(e => e with { IsEnabled = _enabled[e.Id] })], Problems);

        public StartupStatus? ReadStatus(StartupEntry entry) =>
            _enabled.TryGetValue(entry.Id, out var enabled) ? new StartupStatus(enabled) : null;

        public void SetEnabled(StartupEntry entry, bool enabled)
        {
            Changes.Add($"{(enabled ? "on" : "off")} {entry.Id}");
            _enabled[entry.Id] = enabled;
        }
    }

    private sealed class NoRegistry : IRegistryStore
    {
        public bool KeyExists(RegistryKeyPath key) => false;

        public void Export(RegistryKeyPath key, string regFile) => throw new NotSupportedException();

        public void DeleteTree(RegistryKeyPath key) => throw new NotSupportedException();
    }
}
