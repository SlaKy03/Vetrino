using System.Globalization;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Repairs;

namespace Vetrino.Core.Safety.Logging;

/// <summary>
/// Turns the action log into the sections of the activity page: one section per run, newest first,
/// titled with the time the run started so that two runs of the same action can be told apart.
/// </summary>
public sealed class ActivityViewBuilder(CultureInfo? culture = null)
{
    private readonly CultureInfo _culture = culture ?? CultureInfo.CurrentUICulture;

    public IReadOnlyList<ViewSection> Build(IReadOnlyList<ActionLogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var rows = new RepairsViewBuilder(_culture);
        return
        [
            .. entries
                .GroupBy(e => e.RunId)
                .Select(g => (Started: g.Min(e => e.Time), Run: ActionHistory.ToRuns(g)[0]))
                .OrderByDescending(r => r.Started)
                .Select(r =>
                {
                    var section = rows.Build([r.Run])[0];
                    var title = string.Format(
                        _culture, Text.Get(TextKeys.ActivityRunTitle, _culture), r.Started.ToLocalTime(), section.Title);
                    return section with { Title = title };
                }),
        ];
    }
}
