namespace Vetrino.Core.Updates;

/// <summary>An update that Windows Update has found and that is not installed yet.</summary>
public sealed record PendingUpdate(
    string Title,
    IReadOnlyList<string> Articles,
    long SizeBytes,
    string Category,
    bool IsDriver,
    bool MayNeedRestart);

/// <summary>What an entry of the Windows Update history describes.</summary>
public enum UpdateOperation
{
    Install,
    Uninstall,
}

/// <summary>How an operation of the history ended. The values are the ones Windows Update reports.</summary>
public enum UpdateResult
{
    NotStarted = 0,
    InProgress = 1,
    Succeeded = 2,
    SucceededWithErrors = 3,
    Failed = 4,
    Canceled = 5,
}

/// <summary>One entry of the Windows Update history. <see cref="ErrorCode"/> is the HRESULT, 0 when there is none.</summary>
public sealed record UpdateHistoryEntry(
    DateTimeOffset Date,
    string Title,
    UpdateOperation Operation,
    UpdateResult Result,
    int ErrorCode);

/// <summary>
/// What was read from Windows Update. A part that could not be read is null and its reason is in the matching
/// problem text, so a failed search still shows the history. <see cref="Searching"/> marks the first look, which
/// is shown while the search (the slow part, it needs the network) is still running.
/// </summary>
public sealed record UpdateSnapshot(
    IReadOnlyList<PendingUpdate>? Pending,
    string? PendingProblem,
    IReadOnlyList<UpdateHistoryEntry>? History,
    string? HistoryProblem,
    bool? RestartPending,
    bool Searching = false);
