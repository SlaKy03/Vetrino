using System.Globalization;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Repairs;

/// <summary>
/// Turns finished runs into the sections the window and the HTML report show: one section per run,
/// one row per change. Applied changes are good, failed or refused ones need attention.
/// </summary>
public sealed class RepairsViewBuilder(CultureInfo? culture = null)
{
    private readonly CultureInfo _culture = culture ?? CultureInfo.CurrentUICulture;

    public IReadOnlyList<ViewSection> Build(IReadOnlyList<RunReport> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        return [.. runs.Select(Section)];
    }

    private ViewSection Section(RunReport run)
    {
        var title = run.Mode == ExecutionMode.Simulate
            ? string.Format(_culture, Text.Get(TextKeys.RepairReportSimulated, _culture), run.Title)
            : run.Title;

        var rows = run.Results.Select(Row).ToList();
        if (rows.Count == 0)
        {
            rows.Add(new ViewRow(run.Title, Text.Get(TextKeys.RepairNothingToDo, _culture)));
        }

        return new ViewSection(title, rows);
    }

    private ViewRow Row(ChangeResult result)
    {
        var value = SafetyText.Describe(result.Outcome);
        if (!string.IsNullOrWhiteSpace(result.Detail))
        {
            value += ". " + result.Detail;
        }

        var level = result.Outcome switch
        {
            ChangeOutcome.Applied => RowLevel.Good,
            ChangeOutcome.Failed or ChangeOutcome.Blocked => RowLevel.Warning,
            _ => RowLevel.Normal,
        };

        return new ViewRow($"{SafetyText.Describe(result.Kind)}: {result.Target}", value, level);
    }
}
