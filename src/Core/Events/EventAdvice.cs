using Vetrino.Core.Repairs;

namespace Vetrino.Core.Events;

/// <summary>One thing to try after a problem found in the event log.</summary>
public enum AdviceStep
{
    Backup,
    RestorePoint,
    ComponentStore,
    SystemFiles,
    MemoryTest,
    DiskCheck,
    Drivers,
    GraphicsDriver,
    PowerAndHeat,
    RemoveNewHardware,
    WindowsUpdates,
    ResetWindowsUpdate,
    RestartService,
    ReinstallApp,
}

/// <summary>A step of the advice, with the Vetrino repair that does it when there is one.</summary>
public sealed record AdviceItem(AdviceStep Step, RepairId? Repair);

/// <summary>
/// What to try for each kind of problem, in the order to try it: back up and create a restore point before
/// changing anything, then check the component store with DISM before System File Checker (SFC repairs files
/// from that store), then the more invasive steps.
/// </summary>
public static class EventAdvice
{
    /// <summary>
    /// The order of the steps when the steps of several problems are put in one list. The reasons:
    /// first protect what exists (backup, restore point); then rule out the hardware, because a failing drive
    /// or bad memory makes every later repair unreliable; then the quick fixes aimed at one service, program or
    /// driver; then the Windows repairs (DISM before SFC, which takes its good copies from the component store);
    /// and the Windows updates last, because installing them needs a healthy component store.
    /// </summary>
    public static IReadOnlyList<AdviceStep> Sequence { get; } =
    [
        AdviceStep.Backup,
        AdviceStep.RestorePoint,
        AdviceStep.PowerAndHeat,
        AdviceStep.RemoveNewHardware,
        AdviceStep.DiskCheck,
        AdviceStep.MemoryTest,
        AdviceStep.RestartService,
        AdviceStep.ReinstallApp,
        AdviceStep.GraphicsDriver,
        AdviceStep.Drivers,
        AdviceStep.ComponentStore,
        AdviceStep.SystemFiles,
        AdviceStep.ResetWindowsUpdate,
        AdviceStep.WindowsUpdates,
    ];

    public static IReadOnlyList<AdviceItem> For(EventTopic topic, StopCause cause = StopCause.Unknown) =>
        Steps(topic, cause).Select(Item).ToList();

    /// <summary>
    /// The steps for several problems at once: every step that any of them needs, once, in the order of
    /// <see cref="Sequence"/>. A problem that needs no step (a crash started by hand) adds nothing.
    /// </summary>
    public static IReadOnlyList<AdviceItem> Combine(IEnumerable<(EventTopic Topic, StopCause Cause)> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);

        var needed = problems.SelectMany(p => Steps(p.Topic, p.Cause)).ToHashSet();
        return Sequence.Where(needed.Contains).Select(Item).ToList();
    }

    public static RepairId? RepairOf(AdviceStep step) => step switch
    {
        AdviceStep.RestorePoint => RepairId.RestorePoint,
        AdviceStep.ComponentStore => RepairId.ComponentStore,
        AdviceStep.SystemFiles => RepairId.SystemFiles,
        AdviceStep.ResetWindowsUpdate => RepairId.WindowsUpdate,
        _ => null,
    };

    private static AdviceItem Item(AdviceStep step) => new(step, RepairOf(step));

    private static AdviceStep[] Steps(EventTopic topic, StopCause cause) => topic switch
    {
        EventTopic.BlueScreen => BlueScreen(cause),
        EventTopic.UnexpectedShutdown => [AdviceStep.PowerAndHeat, AdviceStep.MemoryTest, AdviceStep.WindowsUpdates],
        EventTopic.Disk => [AdviceStep.Backup, AdviceStep.DiskCheck],
        EventTopic.Hardware => [AdviceStep.PowerAndHeat, AdviceStep.Drivers, AdviceStep.WindowsUpdates],
        EventTopic.Driver => [AdviceStep.RestorePoint, AdviceStep.Drivers, AdviceStep.ComponentStore, AdviceStep.SystemFiles],
        EventTopic.Graphics => [AdviceStep.RestorePoint, AdviceStep.GraphicsDriver, AdviceStep.PowerAndHeat],
        EventTopic.Service => [AdviceStep.RestartService, AdviceStep.ComponentStore, AdviceStep.SystemFiles],
        EventTopic.Application => [AdviceStep.ReinstallApp, AdviceStep.ComponentStore, AdviceStep.SystemFiles],
        EventTopic.Update => [AdviceStep.RestorePoint, AdviceStep.ComponentStore, AdviceStep.SystemFiles, AdviceStep.ResetWindowsUpdate],
        _ => [],
    };

    private static AdviceStep[] BlueScreen(StopCause cause) => cause switch
    {
        StopCause.Memory => [AdviceStep.MemoryTest, AdviceStep.Drivers, AdviceStep.WindowsUpdates],
        StopCause.Driver => [AdviceStep.RestorePoint, AdviceStep.Drivers, AdviceStep.WindowsUpdates, AdviceStep.ComponentStore, AdviceStep.SystemFiles],
        StopCause.Graphics => [AdviceStep.RestorePoint, AdviceStep.GraphicsDriver, AdviceStep.WindowsUpdates, AdviceStep.PowerAndHeat],
        StopCause.Disk => [AdviceStep.Backup, AdviceStep.DiskCheck, AdviceStep.ComponentStore, AdviceStep.SystemFiles],
        StopCause.SystemFiles => [AdviceStep.RestorePoint, AdviceStep.ComponentStore, AdviceStep.SystemFiles, AdviceStep.WindowsUpdates],
        StopCause.Power => [AdviceStep.PowerAndHeat, AdviceStep.Drivers, AdviceStep.WindowsUpdates],
        StopCause.Hardware => [AdviceStep.PowerAndHeat, AdviceStep.RemoveNewHardware, AdviceStep.MemoryTest],
        // A crash started by hand needs no repair.
        StopCause.Manual => [],
        _ => [AdviceStep.RestorePoint, AdviceStep.WindowsUpdates, AdviceStep.Drivers, AdviceStep.ComponentStore, AdviceStep.SystemFiles, AdviceStep.MemoryTest],
    };
}
