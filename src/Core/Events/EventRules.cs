namespace Vetrino.Core.Events;

/// <summary>
/// Which event means what. A rule is a provider (the name Windows gives the
/// source of the event) and the event ids that point to one kind of problem.
/// </summary>
internal static class EventRules
{
    private sealed record Rule(EventTopic Topic, string[] Providers, int[] Ids);

    private static readonly Rule[] Rules =
    [
        new(EventTopic.BlueScreen, ["Microsoft-Windows-WER-SystemErrorReporting", "BugCheck"], [1001]),
        new(EventTopic.UnexpectedShutdown, ["Microsoft-Windows-Kernel-Power"], [41]),
        new(EventTopic.UnexpectedShutdown, ["EventLog"], [6008]),
        new(EventTopic.Disk, ["disk"], [7, 11, 15, 51, 52, 153]),
        new(EventTopic.Disk, ["Ntfs", "Microsoft-Windows-Ntfs"], [55, 137]),
        new(EventTopic.Disk, ["storahci", "stornvme"], [129]),
        new(EventTopic.Hardware, ["Microsoft-Windows-WHEA-Logger"], [1, 17, 18, 19, 20, 47]),
        new(EventTopic.Driver, ["Microsoft-Windows-Kernel-PnP"], [219]),
        new(EventTopic.Graphics, ["Display"], [4101]),
        new(EventTopic.Service, ["Service Control Manager"], [7000, 7001, 7009, 7011, 7023, 7024, 7031, 7034]),
        new(EventTopic.Application, ["Application Error", "Application Hang", ".NET Runtime"], [1000, 1002, 1026]),
        new(EventTopic.Update, ["Microsoft-Windows-WindowsUpdateClient"], [20, 31]),
    ];

    /// <summary>The problem this event points to, or <see langword="null"/> when no rule knows it.</summary>
    public static EventTopic? Match(LogEvent logEvent)
    {
        foreach (var rule in Rules)
        {
            if (Array.IndexOf(rule.Ids, logEvent.Id) >= 0 && IsProvider(rule.Providers, logEvent.Provider))
            {
                return rule.Topic;
            }
        }

        return null;
    }

    /// <summary>
    /// Events that fill the log on healthy PCs and say nothing useful, so they never
    /// count as a recurring error. DCOM 10016 is the well-known one.
    /// </summary>
    public static bool IsNoise(LogEvent logEvent) =>
        logEvent.Id == 10016 && IsProvider(["Microsoft-Windows-DistributedCOM", "DCOM"], logEvent.Provider);

    private static bool IsProvider(string[] names, string provider) =>
        Array.Exists(names, name => name.Equals(provider, StringComparison.OrdinalIgnoreCase));
}
