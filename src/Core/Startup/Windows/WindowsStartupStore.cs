using System.Runtime.Versioning;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Startup.Windows;

/// <summary>Startup programs and scheduled tasks of the running PC. A source that cannot be read does not hide the other.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsStartupStore(WindowsStartupRegistry? registry = null, WindowsScheduledTasks? tasks = null) : IStartupStore
{
    private readonly WindowsStartupRegistry _registry = registry ?? new WindowsStartupRegistry(new StartupRegistryLayout());
    private readonly WindowsScheduledTasks _tasks = tasks ?? new WindowsScheduledTasks();

    public StartupList ReadAll()
    {
        var entries = new List<StartupEntry>();
        var problems = new List<string>();

        try
        {
            entries.AddRange(_registry.Read(problems));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            problems.Add(Text.Format(TextKeys.StartupProblemPrograms, ex.Message));
        }

        try
        {
            entries.AddRange(_tasks.Read(problems));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            problems.Add(Text.Format(TextKeys.StartupProblemTasks, ex.Message));
        }

        return new StartupList(entries, problems);
    }

    public StartupStatus? ReadStatus(StartupEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsTask ? _tasks.ReadStatus(entry) : _registry.ReadStatus(entry);
    }

    public void SetEnabled(StartupEntry entry, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.IsTask)
        {
            _tasks.SetEnabled(entry, enabled);
        }
        else
        {
            _registry.SetEnabled(entry, enabled);
        }
    }
}
