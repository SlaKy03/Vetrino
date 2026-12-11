using System.Globalization;
using System.Runtime.Versioning;
using Vetrino.Core.Startup.Windows;

namespace Vetrino.Core.Updates.Windows;

/// <summary>
/// Asks the Windows Update Agent (the <c>Microsoft.Update.Session</c> automation object, the interface Microsoft
/// documents for this) which updates are waiting and what the history says. Only read-only members are used:
/// nothing is downloaded, installed, hidden or changed, and no other program is started.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsUpdateSource : IUpdateSource
{
    // Software and driver updates that are not installed and that the user has not hidden.
    private const string SearchCriteria = "IsInstalled=0 and IsHidden=0";

    /// <summary>IUpdate.Type: 2 is a driver.</summary>
    private const int DriverType = 2;

    /// <summary>InstallationBehavior.RebootBehavior: 0 is "never reboots".</summary>
    private const int NeverReboots = 0;

    public IReadOnlyList<PendingUpdate> SearchPending()
    {
        var searcher = Com.Required(Com.Call(Com.Create("Microsoft.Update.Session"), "CreateUpdateSearcher"), "CreateUpdateSearcher");
        var result = Com.Required(Com.Call(searcher, "Search", SearchCriteria), "Search");
        var updates = new List<PendingUpdate>();
        foreach (var update in FromZero(Com.Required(Com.Get(result, "Updates"), "Updates")))
        {
            updates.Add(ToPending(update));
        }

        return updates;
    }

    public IReadOnlyList<UpdateHistoryEntry> ReadHistory(int max)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(max, 1);

        var searcher = Com.Required(Com.Call(Com.Create("Microsoft.Update.Session"), "CreateUpdateSearcher"), "CreateUpdateSearcher");
        var total = Convert.ToInt32(Com.Call(searcher, "GetTotalHistoryCount"), CultureInfo.InvariantCulture);
        if (total <= 0)
        {
            return [];
        }

        var entries = new List<UpdateHistoryEntry>();
        var collection = Com.Required(Com.Call(searcher, "QueryHistory", 0, Math.Min(total, max)), "QueryHistory");
        foreach (var entry in FromZero(collection))
        {
            entries.Add(ToHistory(entry));
        }

        return entries;
    }

    public bool? ReadRestartPending()
    {
        var info = Com.Create("Microsoft.Update.SystemInfo");
        return Convert.ToBoolean(Com.Get(info, "RebootRequired"), CultureInfo.InvariantCulture);
    }

    private static PendingUpdate ToPending(object update)
    {
        var articles = FromZero(Com.Required(Com.Get(update, "KBArticleIDs"), "KBArticleIDs"))
            .Select(a => Convert.ToString(a, CultureInfo.InvariantCulture) ?? string.Empty)
            .Where(a => a.Length > 0)
            .ToList();

        var category = FromZero(Com.Required(Com.Get(update, "Categories"), "Categories"))
            .Select(c => Com.Text(c, "Name"))
            .FirstOrDefault() ?? string.Empty;

        var behavior = Com.Get(update, "InstallationBehavior") is { } install
            ? Convert.ToInt32(Com.Get(install, "RebootBehavior"), CultureInfo.InvariantCulture)
            : NeverReboots;

        return new PendingUpdate(
            Com.Text(update, "Title"),
            articles,
            Convert.ToInt64(Com.Get(update, "MaxDownloadSize"), CultureInfo.InvariantCulture),
            category,
            Convert.ToInt32(Com.Get(update, "Type"), CultureInfo.InvariantCulture) == DriverType,
            behavior != NeverReboots);
    }

    private static UpdateHistoryEntry ToHistory(object entry)
    {
        // The date is UTC. The operation is 1 for an installation and 2 for a removal.
        var date = Com.Get(entry, "Date") is DateTime time
            ? new DateTimeOffset(DateTime.SpecifyKind(time, DateTimeKind.Utc))
            : DateTimeOffset.UnixEpoch;
        var operation = Convert.ToInt32(Com.Get(entry, "Operation"), CultureInfo.InvariantCulture);
        var result = Convert.ToInt32(Com.Get(entry, "ResultCode"), CultureInfo.InvariantCulture);
        return new UpdateHistoryEntry(
            date,
            Com.Text(entry, "Title"),
            operation == 2 ? UpdateOperation.Uninstall : UpdateOperation.Install,
            Enum.IsDefined(typeof(UpdateResult), result) ? (UpdateResult)result : UpdateResult.NotStarted,
            Convert.ToInt32(Com.Get(entry, "HResult"), CultureInfo.InvariantCulture));
    }

    /// <summary>The items of a Windows Update collection. These count from 0, unlike the Task Scheduler ones.</summary>
    private static IEnumerable<object> FromZero(object collection)
    {
        var count = Com.Count(collection);
        for (var i = 0; i < count; i++)
        {
            if (Com.Item(collection, i) is { } item)
            {
                yield return item;
            }
        }
    }
}
