namespace Vetrino.Core.Safety;

/// <summary>
/// A change that puts the PC back as it was, such as starting a service the same plan stopped. The runner does
/// not give these up: they still run after an earlier step failed, and when the run is cut short because the
/// action log cannot be written (a full disk), so a service is never left stopped by half a plan.
/// </summary>
public interface IRestoreStep : IChange
{
    bool PutsBack { get; }
}
