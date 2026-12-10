using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Startup;

/// <summary>
/// Turns one startup item off or back on, the way Task Manager and Task Scheduler do: nothing is deleted,
/// so the change can always be undone. Items of Windows security are refused, and machine-wide items and
/// scheduled tasks need administrator rights, and an item Task Manager shows greyed out is left as it is.
/// After the change the state is read again to be sure it was kept.
/// </summary>
public sealed class StartupChange : IChange
{
    private readonly IStartupStore _store;
    private readonly RepairEnvironment _environment;

    internal StartupChange(StartupEntry entry, bool enable, IStartupStore store, RepairEnvironment environment)
    {
        Entry = entry;
        Enable = enable;
        _store = store;
        _environment = environment;
    }

    public StartupEntry Entry { get; }

    /// <summary>True to turn the item on, false to turn it off.</summary>
    public bool Enable { get; }

    public ChangeKind Kind => Enable ? ChangeKind.EnableStartupItem : ChangeKind.DisableStartupItem;

    public string Target => $"{Entry.Name} ({Entry.Location})";

    public ChangeCheck Check()
    {
        if (!_environment.IsWindows)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNotWindows));
        }

        if (Entry.IsProtected)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.StartupReasonProtected));
        }

        if (Entry.NeedsAdministrator && !_environment.IsAdministrator)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNeedsAdmin));
        }

        StartupStatus? status;
        try
        {
            status = _store.ReadStatus(Entry);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A check never throws: an item whose state cannot be read is simply not changed.
            return ChangeCheck.Blocked(Text.Format(TextKeys.StartupReasonUnreadable, ex.Message));
        }

        if (status is not { } current)
        {
            return ChangeCheck.NotFound(Text.Get(TextKeys.StartupReasonGone));
        }

        if (current.IsLocked)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.StartupReasonLocked));
        }

        return current.IsEnabled == Enable
            ? ChangeCheck.NotFound(Text.Get(Enable ? TextKeys.StartupReasonAlreadyEnabled : TextKeys.StartupReasonAlreadyDisabled))
            : ChangeCheck.Ready;
    }

    public string? Apply()
    {
        _store.SetEnabled(Entry, Enable);
        if (_store.ReadStatus(Entry)?.IsEnabled != Enable)
        {
            throw new InvalidOperationException(Text.Get(TextKeys.StartupNotKept));
        }

        return Text.Get(Enable ? TextKeys.StartupDetailEnabled : TextKeys.StartupDetailDisabled);
    }
}
