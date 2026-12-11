using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Logging;
using Vetrino.Core.Safety.Protection;
using Vetrino.Core.Settings;

namespace Vetrino.Core.Safety;

/// <summary>
/// Where Vetrino keeps its own data, and the safety services built on it.
/// Default folder: <c>%LOCALAPPDATA%\Vetrino</c>, with <c>Logs</c> and <c>Backups</c>.
/// </summary>
public sealed class SafetyServices
{
    private SafetyServices(string dataDirectory, IRegistryStore registry, PathEnvironment? environment, int keepDays)
    {
        DataDirectory = Path.GetFullPath(dataDirectory);
        Log = new JsonLinesActionLog(Path.Combine(DataDirectory, "Logs"));
        Backups = new BackupStore(Path.Combine(DataDirectory, "Backups"), keepDays: keepDays);

        var paths = environment is null
            ? ProtectedPaths.ForSystem(DataDirectory)
            : new ProtectedPaths(environment with { OwnDirectories = [.. environment.OwnDirectories, DataDirectory] });
        Deleter = new SafeDeleter(paths, new ProtectedRegistryKeys(), registry, Backups);
    }

    /// <summary>Folder for logs and backups. It is protected from deletion.</summary>
    public string DataDirectory { get; }

    public JsonLinesActionLog Log { get; }

    public BackupStore Backups { get; }

    public SafeDeleter Deleter { get; }

    public static string DefaultDataDirectory
    {
        get
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(string.IsNullOrEmpty(local) ? Path.GetTempPath() : local, AppInfo.Name);
        }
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
