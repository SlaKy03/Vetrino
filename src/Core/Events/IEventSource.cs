namespace Vetrino.Core.Events;

/// <summary>
/// Where the diagnosis reads events from. The real one reads the Windows event
/// logs; tests use a fake. Reading never changes the PC.
/// </summary>
public interface IEventSource
{
    /// <summary>
    /// Returns warnings, errors and critical events newer than <paramref name="since"/>,
    /// at most <paramref name="maxPerLog"/> per log, newest first.
    /// </summary>
    EventReadResult Read(DateTimeOffset since, int maxPerLog);
}
