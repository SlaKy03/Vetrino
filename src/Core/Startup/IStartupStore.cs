using Vetrino.Core.Localization;

namespace Vetrino.Core.Startup;

/// <summary>Reads startup items and turns them on or off. Windows and the tests each have their own store.</summary>
public interface IStartupStore
{
    /// <summary>Reads every item. A source that cannot be read is reported in <see cref="StartupList.Problems"/>.</summary>
    StartupList ReadAll();

    /// <summary>The current state of an item, or null when it is no longer there.</summary>
    StartupStatus? ReadStatus(StartupEntry entry);

    /// <summary>Turns an item on or off without deleting anything. Throws on failure.</summary>
    void SetEnabled(StartupEntry entry, bool enabled);
}

/// <summary>Used where there is nothing to read (not Windows).</summary>
public sealed class UnavailableStartupStore : IStartupStore
{
    public StartupList ReadAll() => new([], [Text.Get(TextKeys.SafetyReasonNotWindows)]);

    public StartupStatus? ReadStatus(StartupEntry entry) => null;

    public void SetEnabled(StartupEntry entry, bool enabled) =>
        throw new PlatformNotSupportedException(Text.Get(TextKeys.SafetyReasonNotWindows));
}
