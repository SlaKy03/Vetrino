using System.Runtime.Versioning;
using System.Security.Principal;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Logging;
using Vetrino.Core.Safety.Protection;
using Vetrino.Core.Settings;

namespace Vetrino.Core.Safety;

/// <summary>
/// Where Vetrino keeps its own data, and the safety services built on it.
/// Default folder: see <see cref="DefaultDataDirectory"/>, with <c>Logs</c> and <c>Backups</c>.
/// </summary>
public sealed class SafetyServices
{
    private SafetyServices(string dataDirectory, IRegistryStore registry, PathEnvironment? environment, int keepDays)
    {
        DataDirectory = Path.GetFullPath(dataDirectory);
        Log = new JsonLinesActionLog(Path.Combine(DataDirectory, "Logs"));
        Backups = new BackupStore(Path.Combine(DataDirectory, "Backups"), keepDays: keepDays);

        // On the running system the folder of the account stays protected too when the shared one is used:
        // it holds the history from before.
        var own = environment ?? PathEnvironment.FromSystem(DataDirectory);
        var extra = environment is null ? UserDataDirectory : DataDirectory;
        var paths = new ProtectedPaths(own with { OwnDirectories = [.. own.OwnDirectories, extra] });
        Deleter = new SafeDeleter(paths, new ProtectedRegistryKeys(), registry, Backups);
    }

    /// <summary>Folder for logs and backups. It is protected from deletion.</summary>
    public string DataDirectory { get; }

    public JsonLinesActionLog Log { get; }

    public BackupStore Backups { get; }

    public SafeDeleter Deleter { get; }

    private static readonly Lazy<string> SystemDataDirectory = new(ChooseDataDirectory);

    /// <summary>
    /// Folder for logs and backups: <c>%ProgramData%\Vetrino</c> when Vetrino runs as administrator and that folder
    /// is safe (see <see cref="SharedDataFolder"/>), so every administrator account of the PC sees the same history;
    /// otherwise <see cref="UserDataDirectory"/>.
    /// </summary>
    public static string DefaultDataDirectory => SystemDataDirectory.Value;

    /// <summary>Folder of the current account, <c>%LOCALAPPDATA%\Vetrino</c>, for its own settings and reports.</summary>
    public static string UserDataDirectory
    {
        get
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(string.IsNullOrEmpty(local) ? Path.GetTempPath() : local, AppInfo.Name);
        }
    }

    private static string ChooseDataDirectory()
    {
        if (OperatingSystem.IsWindows() && IsElevated() && SharedDataFolder.Prepare(SharedDataFolder.DefaultPath) is { } shared)
        {
            return shared;
        }

        return UserDataDirectory;
    }

    [SupportedOSPlatform("windows")]
    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>Services for the running system.</summary>
    public static SafetyServices CreateDefault(string? dataDirectory = null) =>
        new(
            dataDirectory ?? DefaultDataDirectory,
            SystemRegistry(),
            null,
            BackupRetentionSetting.Load(BackupRetentionSetting.PathIn(dataDirectory ?? DefaultDataDirectory)));

    /// <summary>Services with a chosen environment and registry, for tests.</summary>
    public static SafetyServices Create(string dataDirectory, PathEnvironment environment, IRegistryStore registry) =>
        new(dataDirectory, registry, environment, BackupStore.DefaultKeepDays);

    /// <summary>A runner that writes to this action log.</summary>
    public ActionRunner CreateRunner(IConfirmationPrompt prompt, TimeProvider? time = null) => new(Log, prompt, time);

    private static IRegistryStore SystemRegistry() =>
        OperatingSystem.IsWindows() ? new WindowsRegistryStore() : new UnavailableRegistryStore();
}
