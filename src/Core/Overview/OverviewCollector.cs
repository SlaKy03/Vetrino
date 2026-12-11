namespace Vetrino.Core.Overview;

/// <summary>
/// Reads every section from a source. A section that fails is left empty and
/// reported as a problem, so one broken query never hides the rest.
/// </summary>
public static class OverviewCollector
{
    public static PcOverview Collect(
        IOverviewSource source,
        TimeProvider? time = null,
        IProgress<OverviewSection>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        var problems = new List<SectionProblem>();

        T? Read<T>(OverviewSection section, Func<T?> read)
            where T : class
        {
            progress?.Report(section);
            try
            {
                return read();
            }
            catch (Exception ex)
            {
                problems.Add(new SectionProblem(section, ex.Message));
                return null;
            }
        }

        var computer = Read(OverviewSection.Computer, source.ReadComputer);
        var windows = Read(OverviewSection.Windows, source.ReadWindows);
        var hardware = Read(OverviewSection.Hardware, source.ReadHardware);
        var memory = Read(OverviewSection.Memory, source.ReadMemory);
        var disks = Read(OverviewSection.Disks, source.ReadDisks);
        var startup = Read(OverviewSection.Startup, source.ReadStartup);
        var security = Read(OverviewSection.Security, source.ReadSecurity);
        var network = Read(OverviewSection.Network, source.ReadNetwork);
        var battery = Read(OverviewSection.Battery, source.ReadBattery);

        // The restart flag is one yes or no, so it is read by hand; when it cannot be read it is simply not shown.
        bool? restartPending = null;
        try
        {
            restartPending = source.ReadRestartPending();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            restartPending = null;
        }

        return new PcOverview(
            (time ?? TimeProvider.System).GetLocalNow(),
            computer,
            windows,
            hardware,
            memory,
            disks,
            startup,
            security,
            problems,
            network,
            restartPending,
            battery);
    }
}
