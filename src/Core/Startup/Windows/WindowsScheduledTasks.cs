using System.Globalization;
using System.Runtime.Versioning;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Startup.Windows;

/// <summary>
/// Scheduled tasks that are not part of Windows, read through the Task Scheduler interface. Tasks in the
/// <c>\Microsoft</c> folder belong to Windows and are skipped. Turning a task off only clears its
/// "enabled" flag, as Task Scheduler does: the task, its triggers and its actions stay as they are.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsScheduledTasks
{
    /// <summary>TASK_ENUM_HIDDEN: hidden tasks are listed too.</summary>
    private const int IncludeHidden = 1;

    /// <summary>TASK_ACTION_EXEC: an action that starts a program.</summary>
    private const int ExecAction = 0;

    /// <summary>HRESULT_FROM_WIN32(ERROR_FILE_NOT_FOUND) and (ERROR_PATH_NOT_FOUND): the task or folder is gone.</summary>
    private static readonly int[] NotFoundCodes = [unchecked((int)0x80070002), unchecked((int)0x80070003)];

    /// <summary>
    /// Reads every task outside the Windows folders. A folder or a task that cannot be read is skipped
    /// and reported in <paramref name="problems"/>, so one bad entry does not hide the others.
    /// </summary>
    public IReadOnlyList<StartupEntry> Read(ICollection<string> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);

        var entries = new List<StartupEntry>();
        var root = Com.Required(Com.Call(Connect(), "GetFolder", @"\"), "GetFolder");
        Walk(root, @"\", entries, problems);
        return entries;
    }

    public StartupStatus? ReadStatus(StartupEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Find(entry.Key) is { } task ? new StartupStatus(IsEnabled(task)) : null;
    }

    /// <summary>
    /// Sets the "enabled" flag of the task and nothing else. The rules are checked again here, so this
    /// class alone can never change a task of Windows.
    /// </summary>
    public void SetEnabled(StartupEntry entry, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!entry.IsTask || entry.IsProtected)
        {
            throw new InvalidOperationException(entry.Id);
        }

        var task = Find(entry.Key) ?? throw new InvalidOperationException(entry.Id);
        Com.Set(task, "Enabled", enabled);
    }

    private static object Connect()
    {
        var service = Com.Create("Schedule.Service");
        Com.Call(service, "Connect");
        return service;
    }

    private static void Walk(object folder, string folderPath, List<StartupEntry> entries, ICollection<string> problems)
    {
        if (StartupRules.IsWindowsTaskFolder(folderPath))
        {
            return;
        }

        // Every item is fetched on its own: a task deleted or unreadable while the list is walked
        // is reported and skipped, and the rest of the folder is still read.
        foreach (var task in Each(folder, "GetTasks", IncludeHidden, folderPath, problems))
        {
            try
            {
                entries.Add(ToEntry(task, folderPath));
            }
            catch (Exception ex) when (IsReadError(ex))
            {
                Report(problems, folderPath, ex);
            }
        }

        foreach (var subFolder in Each(folder, "GetFolders", 0, folderPath, problems))
        {
            var path = folderPath;
            try
            {
                path = Com.Text(subFolder, "Path");
                Walk(subFolder, path, entries, problems);
            }
            catch (Exception ex) when (IsReadError(ex))
            {
                Report(problems, path, ex);
            }
        }
    }

    // The items of GetTasks or GetFolders. A list that cannot be had, or an item that cannot be read, is reported.
    private static List<object> Each(object folder, string method, int flags, string folderPath, ICollection<string> problems)
    {
        var items = new List<object>();
        object collection;
        int count;
        try
        {
            collection = Com.Required(Com.Call(folder, method, flags), method);
            count = Com.Count(collection);
        }
        catch (Exception ex) when (IsReadError(ex))
        {
            Report(problems, folderPath, ex);
            return items;
        }

        for (var i = 1; i <= count; i++)
        {
            try
            {
                if (Com.Item(collection, i) is { } item)
                {
                    items.Add(item);
                }
            }
            catch (Exception ex) when (IsReadError(ex))
            {
                Report(problems, folderPath, ex);
            }
        }

        return items;
    }

    private static void Report(ICollection<string> problems, string folderPath, Exception ex) =>
        problems.Add(Text.Format(TextKeys.StartupProblemTasks, $"{folderPath}: {ex.Message}"));

    private static StartupEntry ToEntry(object task, string folderPath)
    {
        var path = Com.Text(task, "Path");
        return new StartupEntry(
            StartupEntry.MakeId(StartupKind.ScheduledTask, true, path),
            StartupKind.ScheduledTask,
            Com.Text(task, "Name"),
            Actions(task),
            Text.Format(TextKeys.StartupLocationTask, folderPath),
            IsMachineWide: true,
            IsEnabled(task),
            path);
    }

    private static bool IsEnabled(object task) => Convert.ToBoolean(Com.Get(task, "Enabled"), CultureInfo.InvariantCulture);

    // The programs the task starts. A task whose definition cannot be read (another user's) shows no command.
    private static string Actions(object task)
    {
        try
        {
            var definition = Com.Required(Com.Get(task, "Definition"), "Definition");
            var actions = Com.Required(Com.Get(definition, "Actions"), "Actions");
            return string.Join(
                " | ",
                Com.Items(actions)
                    .Where(a => Convert.ToInt32(Com.Get(a, "Type"), CultureInfo.InvariantCulture) == ExecAction)
                    .Select(a => $"{Com.Text(a, "Path")} {Com.Text(a, "Arguments")}".Trim()));
        }
        catch (Exception ex) when (IsReadError(ex))
        {
            return string.Empty;
        }
    }

    private static object? Find(string taskPath)
    {
        try
        {
            var folder = Com.Required(Com.Call(Connect(), "GetFolder", StartupRules.TaskFolder(taskPath)), "GetFolder");
            return Com.Call(folder, "GetTask", taskPath[(taskPath.LastIndexOf('\\') + 1)..]);
        }
        catch (Exception ex) when (NotFoundCodes.Contains(ex.HResult))
        {
            // .NET turns these codes into FileNotFoundException and DirectoryNotFoundException, not COMException.
            return null;
        }
    }

    // While listing, any error of one task or folder (COM codes arrive as many .NET exception types)
    // only skips that entry; it is reported, never hidden.
    private static bool IsReadError(Exception ex) => ex is not OutOfMemoryException;
}
