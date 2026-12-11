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

    /// <summary>
    /// Reads the history and the restart state first (both are local and quick) and then asks Windows Update what is
    /// waiting, which needs the network and can take a minute. <paramref name="firstLook"/> gets the snapshot of the
    /// quick part, marked <see cref="UpdateSnapshot.Searching"/>, before the search starts, so a page can show the
    /// history at once. <paramref name="cancellation"/> is checked between the parts and throws
    /// <see cref="OperationCanceledException"/>: a search that is already running is not interrupted, but nothing
    /// is read after it.
    /// </summary>
    public static UpdateSnapshot Collect(
        IUpdateSource source,
        int historyCount = DefaultHistory,
        CancellationToken cancellation = default,
        IProgress<UpdateSnapshot>? firstLook = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(historyCount, 1);

        cancellation.ThrowIfCancellationRequested();
        IReadOnlyList<UpdateHistoryEntry>? history = null;
        string? historyProblem = null;
        try
        {
            history = source.ReadHistory(historyCount);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or OperationCanceledException))
        {
            historyProblem = Text.Format(TextKeys.UpdatesHistoryFailed, Reason(ex));
        }

        cancellation.ThrowIfCancellationRequested();
        bool? restart = null;
        try
        {
            restart = source.ReadRestartPending();
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or OperationCanceledException))
        {
            // Only one line of the summary is missing; the rest is still worth showing.
        }

        firstLook?.Report(new UpdateSnapshot(null, null, history, historyProblem, restart, Searching: true));

        cancellation.ThrowIfCancellationRequested();
        IReadOnlyList<PendingUpdate>? pending = null;
        string? pendingProblem = null;
        try
        {
            pending = source.SearchPending();
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or OperationCanceledException))
        {
            pendingProblem = Text.Format(TextKeys.UpdatesSearchFailed, Reason(ex));
        }

        cancellation.ThrowIfCancellationRequested();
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
