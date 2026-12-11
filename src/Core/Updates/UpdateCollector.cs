using Vetrino.Core.Localization;

namespace Vetrino.Core.Updates;

/// <summary>
/// Reads everything the page and the command show. Each part is read on its own: a search that fails
/// (no network, a blocked service) is reported as text and the history is still read.
/// </summary>
public static class UpdateCollector
{
    /// <summary>How many history entries are read.</summary>
    public const int DefaultHistory = 40;

    public static UpdateSnapshot Collect(IUpdateSource source, int historyCount = DefaultHistory)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(historyCount, 1);

        IReadOnlyList<PendingUpdate>? pending = null;
        string? pendingProblem = null;
        try
        {
            pending = source.SearchPending();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            pendingProblem = Text.Format(TextKeys.UpdatesSearchFailed, Reason(ex));
        }

        IReadOnlyList<UpdateHistoryEntry>? history = null;
        string? historyProblem = null;
        try
        {
            history = source.ReadHistory(historyCount);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            historyProblem = Text.Format(TextKeys.UpdatesHistoryFailed, Reason(ex));
        }

        bool? restart = null;
        try
        {
            restart = source.ReadRestartPending();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Only one line of the summary is missing; the rest is still worth showing.
        }

        return new UpdateSnapshot(pending, pendingProblem, history, historyProblem, restart);
    }

    // A COM error carries the HRESULT: show the documented explanation when there is one.
    private static string Reason(Exception ex) =>
        ex is System.Runtime.InteropServices.COMException com && UpdateErrors.Explain(com.HResult) is not null
            ? UpdateErrors.Describe(com.HResult)
            : ex is System.Runtime.InteropServices.COMException withCode
                ? $"{UpdateErrors.FormatCode(withCode.HResult)}: {withCode.Message}"
                : ex.Message;
}
