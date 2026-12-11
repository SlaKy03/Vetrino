using System.Globalization;
using Vetrino.Core.Events;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Overview.Report;

/// <summary>
/// Builds the HTML report: one self-contained file, with its style inside, no scripts and nothing loaded from the
/// internet, so it can be attached to a ticket as it is. It follows the colours of the system (light or dark), has a
/// switch to change them, and prints on white.
/// </summary>
public static class HtmlReport
{
    /// <param name="overview">What was found about the PC.</param>
    /// <param name="culture">Language of the report (current UI culture by default).</param>
    /// <param name="events">The event log diagnosis; when given, its sections follow the overview.</param>
    /// <param name="actions">Runs of repairs and other actions, shown last as what was done on this PC.</param>
    public static string Render(PcOverview overview, CultureInfo? culture = null, EventDiagnosis? events = null, IReadOnlyList<RunReport>? actions = null)
    {
        ArgumentNullException.ThrowIfNull(overview);
        culture ??= CultureInfo.CurrentUICulture;

        var document = new ReportComposer(culture).Compose(overview, events, actions);
        return new ReportWriter(culture).Write(document);
    }
}
