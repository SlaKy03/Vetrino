using Vetrino.Core.Localization;

namespace Vetrino.Core.Updates;

/// <summary>
/// Where the update information comes from. The real one asks the Windows Update Agent, the official
/// Windows interface for this; tests use a fake. Reading never installs, hides or changes anything.
/// </summary>
public interface IUpdateSource
{
    /// <summary>Asks Windows Update for the updates that are not installed and not hidden. Needs the network and can take a while.</summary>
    IReadOnlyList<PendingUpdate> SearchPending();

    /// <summary>The newest entries of the update history, newest first, at most <paramref name="max"/>.</summary>
    IReadOnlyList<UpdateHistoryEntry> ReadHistory(int max);

    /// <summary>Whether Windows is waiting for a restart to finish updates, or null when it cannot tell.</summary>
    bool? ReadRestartPending();
}

/// <summary>Used where there is nothing to read (not Windows).</summary>
public sealed class UnavailableUpdateSource : IUpdateSource
{
    public IReadOnlyList<PendingUpdate> SearchPending() =>
        throw new PlatformNotSupportedException(Text.Get(TextKeys.SafetyReasonNotWindows));

    public IReadOnlyList<UpdateHistoryEntry> ReadHistory(int max) =>
        throw new PlatformNotSupportedException(Text.Get(TextKeys.SafetyReasonNotWindows));

    public bool? ReadRestartPending() => null;
}
