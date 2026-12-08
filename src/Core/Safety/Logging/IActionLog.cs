namespace Vetrino.Core.Safety.Logging;

/// <summary>Records every change, simulated or real. Entries are only ever added.</summary>
public interface IActionLog
{
    void Write(ActionLogEntry entry);
}
