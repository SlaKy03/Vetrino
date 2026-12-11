using System.Globalization;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Updates;

/// <summary>Turns an <see cref="UpdateSnapshot"/> into translated sections. The window and the console both show these.</summary>
public sealed class UpdatesViewBuilder(CultureInfo? culture = null)
{
    private readonly CultureInfo _culture = culture ?? CultureInfo.CurrentUICulture;

    public IReadOnlyList<ViewSection> Build(UpdateSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return [Summary(snapshot), Pending(snapshot), History(snapshot)];
    }

    private ViewSection Summary(UpdateSnapshot snapshot)
    {
        var rows = new List<ViewRow>();

        if (snapshot.RestartPending is { } restart)
        {
            rows.Add(new ViewRow(
                T(TextKeys.UpdatesRestartPending),
                T(restart ? TextKeys.UpdatesYesRestart : TextKeys.UpdatesNo),
                restart ? RowLevel.Warning : RowLevel.Good));
        }

        if (snapshot.Pending is { } pending)
        {
            rows.Add(new ViewRow(
                T(TextKeys.UpdatesWaiting),
                pending.Count.ToString(_culture),
                pending.Count > 0 ? RowLevel.Warning : RowLevel.Good));
        }
        else if (snapshot.Searching)
        {
            rows.Add(new ViewRow(T(TextKeys.UpdatesWaiting), T(TextKeys.UpdatesSearching)));
        }
        else
        {
            rows.Add(new ViewRow(T(TextKeys.UpdatesWaiting), T(TextKeys.UpdatesNotChecked), RowLevel.Warning));
        }

        if (snapshot.History is { } history)
        {
            var last = history
                .Where(e => e is { Operation: UpdateOperation.Install, Result: UpdateResult.Succeeded })
                .OrderByDescending(e => e.Date)
                .FirstOrDefault();
            rows.Add(new ViewRow(
                T(TextKeys.UpdatesLastInstalled),
                last is null ? T(TextKeys.UpdatesNothingInstalled) : Date(last.Date)));

            var failed = history.Count(e => e.Result is UpdateResult.Failed);
            rows.Add(new ViewRow(
                T(TextKeys.UpdatesFailures),
                failed.ToString(_culture),
                failed > 0 ? RowLevel.Warning : RowLevel.Good));
            if (failed > 0)
            {
                // Resetting the update components is the usual next step; it is on the Repairs page.
                rows.Add(new ViewRow(T(TextKeys.UpdatesFailureHint), string.Empty));
            }
        }

        return new ViewSection(T(TextKeys.UpdatesSectionSummary), rows);
    }

    private ViewSection Pending(UpdateSnapshot snapshot)
    {
        var rows = new List<ViewRow>();
        if (snapshot.Searching)
        {
            rows.Add(new ViewRow(T(TextKeys.UpdatesSearching), string.Empty));
        }
        else if (snapshot.PendingProblem is not null)
        {
            rows.Add(new ViewRow(snapshot.PendingProblem, string.Empty, RowLevel.Warning));
        }
        else if (snapshot.Pending is { Count: 0 })
        {
            rows.Add(new ViewRow(T(TextKeys.UpdatesNoPending), string.Empty, RowLevel.Good));
        }
        else if (snapshot.Pending is { } pending)
        {
            foreach (var update in pending)
            {
                rows.Add(new ViewRow(Title(update.Title), PendingDetail(update)));
            }
        }

        return new ViewSection(T(TextKeys.UpdatesSectionPending), rows);
    }

    private string PendingDetail(PendingUpdate update)
    {
        var parts = new List<string>();
        if (update.Articles.Count > 0)
        {
            parts.Add(string.Join(", ", update.Articles.Select(a => "KB" + a)));
        }

        if (update.Category.Length > 0)
        {
            parts.Add(update.Category);
        }

        if (update.SizeBytes > 0)
        {
            parts.Add(ByteSize.Format(update.SizeBytes, _culture));
        }

        if (update.IsDriver)
        {
            parts.Add(T(TextKeys.UpdatesPartDriver));
        }

        if (update.MayNeedRestart)
        {
            parts.Add(T(TextKeys.UpdatesPartRestart));
        }

        return string.Join(" · ", parts);
    }

    private ViewSection History(UpdateSnapshot snapshot)
    {
        var rows = new List<ViewRow>();
        if (snapshot.HistoryProblem is not null)
        {
            rows.Add(new ViewRow(snapshot.HistoryProblem, string.Empty, RowLevel.Warning));
        }
        else if (snapshot.History is { Count: 0 })
        {
            rows.Add(new ViewRow(T(TextKeys.UpdatesNoHistory), string.Empty));
        }
        else if (snapshot.History is { } history)
        {
            foreach (var entry in history.OrderByDescending(e => e.Date))
            {
                var failed = entry.Result is UpdateResult.Failed;
                rows.Add(new ViewRow(
                    Title(entry.Title),
                    HistoryDetail(entry),
                    failed ? RowLevel.Warning : entry.Result == UpdateResult.Succeeded ? RowLevel.Good : RowLevel.Normal));
            }
        }

        return new ViewSection(T(TextKeys.UpdatesSectionHistory), rows);
    }

    private string HistoryDetail(UpdateHistoryEntry entry)
    {
        var what = T(entry.Operation == UpdateOperation.Uninstall ? TextKeys.UpdatesOpUninstall : TextKeys.UpdatesOpInstall);
        var detail = $"{Date(entry.Date)} · {what}: {Result(entry.Result)}";
        if (entry.ErrorCode != 0 && entry.Result is not UpdateResult.Succeeded)
        {
            detail += " · " + UpdateErrors.Describe(entry.ErrorCode);
        }

        return detail;
    }

    private string Result(UpdateResult result) => T(result switch
    {
        UpdateResult.NotStarted => TextKeys.UpdatesResultNotStarted,
        UpdateResult.InProgress => TextKeys.UpdatesResultInProgress,
        UpdateResult.Succeeded => TextKeys.UpdatesResultSucceeded,
        UpdateResult.SucceededWithErrors => TextKeys.UpdatesResultWithErrors,
        UpdateResult.Failed => TextKeys.UpdatesResultFailed,
        _ => TextKeys.UpdatesResultCanceled,
    });

    private string Date(DateTimeOffset date) =>
        date.ToLocalTime().ToString("g", _culture);

    private string Title(string title) =>
        string.IsNullOrWhiteSpace(title) ? T(TextKeys.UpdatesNoTitle) : title.Trim();

    private static string T(string key) => Text.Get(key);
}
