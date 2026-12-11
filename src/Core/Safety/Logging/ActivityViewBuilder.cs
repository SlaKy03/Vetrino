using System.Globalization;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Repairs;

namespace Vetrino.Core.Safety.Logging;

/// <summary>
/// Turns the action log into the sections of the activity page: one section per run, newest first,
/// titled with the time the run started so that two runs of the same action can be told apart.
/// A filter keeps the runs of one category and, inside them, the changes that match.
/// </summary>
public sealed class ActivityViewBuilder(CultureInfo? culture = null)
{
    private readonly CultureInfo _culture = culture ?? CultureInfo.CurrentUICulture;

    public IReadOnlyList<ViewSection> Build(IReadOnlyList<ActionLogEntry> entries, ActivityFilter? filter = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        filter ??= ActivityFilter.None;

        var rows = new RepairsViewBuilder(_culture);
        return
        [
            .. entries
                .GroupBy(e => e.RunId)
                .Select(g => (Started: g.Min(e => e.Time), Entries: g.ToList()))
                .Where(r => filter.Category is not { } category || ActivityCategories.Of(r.Entries.Select(e => e.Kind)) == category)
                .Select(r => (r.Started, Entries: Keep(r.Entries, filter)))
                .Where(r => r.Entries.Count > 0)
                .OrderByDescending(r => r.Started)
                .Select(r =>
                {
                    var section = rows.Build([ActionHistory.ToRuns(r.Entries)[0]])[0];
                    var title = string.Format(
                        _culture, Text.Get(TextKeys.ActivityRunTitle, _culture), r.Started.ToLocalTime(), section.Title);
                    return section with { Title = title, Rows = [.. section.Rows, .. RunBy(r.Entries)] };
                }),
        ];
    }

    // Who ran it, on which PC and with which Vetrino; nothing for lines written before this was recorded.
    private IEnumerable<ViewRow> RunBy(IReadOnlyList<ActionLogEntry> entries)
    {
        if (entries.FirstOrDefault(e => !string.IsNullOrEmpty(e.User)) is not { } stamped)
        {
            yield break;
        }

        yield return new ViewRow(
            Text.Get(TextKeys.ActivityRunBy, _culture),
            string.Format(_culture, Text.Get(TextKeys.ActivityRunByValue, _culture), stamped.User, stamped.Computer ?? "?", stamped.Version ?? "?"),
            IsDetail: true);
    }

    /// <summary>How many runs the entries hold, before any filter.</summary>
    public static int CountRuns(IReadOnlyList<ActionLogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return entries.Select(e => e.RunId).Distinct(StringComparer.Ordinal).Count();
    }

    // The changes of one run that pass the filter. A run whose title matches the search keeps all its changes.
    private List<ActionLogEntry> Keep(List<ActionLogEntry> run, ActivityFilter filter)
    {
        IEnumerable<ActionLogEntry> kept = run;
        if (filter.OnlyProblems)
        {
            kept = kept.Where(e => ActivityFilter.IsProblem(e.Outcome));
        }

        var search = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(search) && !Contains(run[0].Action, search))
        {
            kept = kept.Where(e => Matches(e, search));
        }

        return [.. kept];
    }

    // The same texts the row shows: kind, target, outcome and detail.
    private bool Matches(ActionLogEntry entry, string search) =>
        Contains(entry.Target, search)
        || Contains(entry.Detail, search)
        || Contains(SafetyText.Describe(entry.Kind), search)
        || Contains(SafetyText.Describe(entry.Outcome), search);

    private bool Contains(string? text, string search) =>
        text is not null && _culture.CompareInfo.IndexOf(text, search, CompareOptions.IgnoreCase) >= 0;
}
