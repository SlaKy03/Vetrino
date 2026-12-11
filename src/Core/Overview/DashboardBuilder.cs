using System.Globalization;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Overview;

/// <summary>The tiles of the dashboard at the top of the overview.</summary>
public enum DashboardTileKind
{
    Computer,
    Windows,
    Uptime,
    Processor,
    Memory,
    Security,
    Disk,
    Network,
    Battery,
    Restart,
    Events,
}

/// <summary>
/// One tile: a small title, one big value and a line of detail. <see cref="Fraction"/> (0 to 1) draws a bar.
/// </summary>
public sealed record DashboardTile(
    DashboardTileKind Kind,
    string Title,
    string Value,
    string? Detail,
    RowLevel Level = RowLevel.Normal,
    double? Fraction = null);

/// <summary>
/// Picks the few facts worth a glance out of a <see cref="PcOverview"/>. A tile whose section could not be
/// read is left out; the detailed list below the dashboard says why.
/// </summary>
public sealed class DashboardBuilder(CultureInfo? culture = null)
{
    private readonly CultureInfo _culture = culture ?? CultureInfo.CurrentUICulture;

    public IReadOnlyList<DashboardTile> Build(PcOverview overview)
    {
        ArgumentNullException.ThrowIfNull(overview);

        var tiles = new List<DashboardTile>();
        AddIfNotNull(tiles, Computer(overview));
        AddIfNotNull(tiles, Windows(overview));
        AddIfNotNull(tiles, Uptime(overview));
        AddIfNotNull(tiles, Processor(overview));
        AddIfNotNull(tiles, Memory(overview));
        AddIfNotNull(tiles, Disk(overview));
        AddIfNotNull(tiles, Security(overview));
        AddIfNotNull(tiles, Network(overview));
        AddIfNotNull(tiles, Battery(overview));
        AddIfNotNull(tiles, Restart(overview));
        return tiles;
    }

    private static void AddIfNotNull(List<DashboardTile> tiles, DashboardTile? tile)
    {
        if (tile is not null)
        {
            tiles.Add(tile);
        }
    }

    private string T(string key, params object?[] args) =>
        args.Length == 0 ? Text.Get(key, _culture) : string.Format(_culture, Text.Get(key, _culture), args);

    private DashboardTile? Computer(PcOverview overview)
    {
        if (overview.Computer is not { } c)
        {
            return null;
        }

        var detail = string.Join(" · ", new[] { c.Manufacturer, c.Model }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()));
        return new DashboardTile(DashboardTileKind.Computer, T(TextKeys.DashboardComputer), c.Name, detail.Length == 0 ? c.UserName : detail);
    }

    private DashboardTile? Windows(PcOverview overview)
    {
        if (overview.Windows is not { } w)
        {
            return null;
        }

        var name = string.IsNullOrWhiteSpace(w.DisplayVersion) ? w.ProductName : $"{w.ProductName} {w.DisplayVersion}";
        return new DashboardTile(
            DashboardTileKind.Windows, T(TextKeys.DashboardWindows), name, T(TextKeys.DashboardBuild, w.Build));
    }

    private DashboardTile? Uptime(PcOverview overview)
    {
        if (overview.Windows is not { } w)
        {
            return null;
        }

        var uptime = overview.CollectedAt - w.LastBoot;
        if (uptime < TimeSpan.Zero)
        {
            return null;
        }

        var value = uptime.TotalDays >= 1
            ? T(TextKeys.DashboardUptimeDays, (int)uptime.TotalDays, uptime.Hours)
            : T(TextKeys.DashboardUptimeHours, uptime.Hours, uptime.Minutes);
        return new DashboardTile(
            DashboardTileKind.Uptime, T(TextKeys.DashboardUptime), value, T(TextKeys.DashboardLastBoot, w.LastBoot.ToString("g", _culture)));
    }

    private DashboardTile? Processor(PcOverview overview)
    {
        if (overview.Hardware?.Processors is not { Count: > 0 } processors)
        {
            return null;
        }

        var cpu = processors[0];
        var cores = processors.Sum(p => p.Cores);
        var threads = processors.Sum(p => p.LogicalProcessors);
        return new DashboardTile(
            DashboardTileKind.Processor,
            T(TextKeys.DashboardProcessor),
            cpu.Name.Trim(),
            T(TextKeys.DashboardProcessorDetail, cores, threads));
    }

    private DashboardTile? Memory(PcOverview overview)
    {
        if (overview.Memory is not { TotalBytes: > 0 } memory)
        {
            return null;
        }

        var used = Math.Clamp(memory.TotalBytes - memory.AvailableBytes, 0, memory.TotalBytes);
        var share = (double)used / memory.TotalBytes;
        return new DashboardTile(
            DashboardTileKind.Memory,
            T(TextKeys.DashboardMemory),
            T(TextKeys.DashboardMemoryValue, ByteSize.Format(used, _culture), ByteSize.Format(memory.TotalBytes, _culture)),
            T(TextKeys.DashboardMemoryDetail, Math.Round(share * 100).ToString("0", _culture), ByteSize.Format(memory.AvailableBytes, _culture)),
            share > 0.9 ? RowLevel.Warning : RowLevel.Normal,
            share);
    }

    private DashboardTile? Security(PcOverview overview)
    {
        if (overview.Security is not { Count: > 0 } checks)
        {
            return null;
        }

        var attention = checks.Count(c => c.Status == SecurityStatus.Warning);
        var ok = checks.Count(c => c.Status == SecurityStatus.Ok);
        var value = attention > 0 ? T(TextKeys.DashboardSecurityAttention, attention) : T(TextKeys.DashboardSecurityAllOk);
        return new DashboardTile(
            DashboardTileKind.Security,
            T(TextKeys.DashboardSecurity),
            value,
            T(TextKeys.DashboardSecurityDetail, ok, checks.Count),
            attention > 0 ? RowLevel.Warning : RowLevel.Good);
    }

    private DashboardTile? Disk(PcOverview overview)
    {
        if (overview.Disks is not { Volumes.Count: > 0 } disks)
        {
            return null;
        }

        var systemRoot = Path.GetPathRoot(Environment.SystemDirectory);
        var volume = disks.Volumes.FirstOrDefault(v => string.Equals(v.Root, systemRoot, StringComparison.OrdinalIgnoreCase))
            ?? disks.Volumes[0];
        if (volume.TotalBytes <= 0)
        {
            return null;
        }

        var usedShare = 1.0 - (double)volume.FreeBytes / volume.TotalBytes;
        var low = (double)volume.FreeBytes / volume.TotalBytes < OverviewViewBuilder.LowFreeSpaceShare;
        return new DashboardTile(
            DashboardTileKind.Disk,
            T(TextKeys.DashboardDisk, volume.Root.TrimEnd('\\')),
            T(TextKeys.DashboardDiskFree, ByteSize.Format(volume.FreeBytes, _culture)),
            T(TextKeys.DashboardDiskDetail, ByteSize.Format(volume.TotalBytes, _culture), Math.Round(usedShare * 100).ToString("0", _culture)),
            low ? RowLevel.Warning : RowLevel.Normal,
            Math.Clamp(usedShare, 0, 1));
    }

    private DashboardTile? Network(PcOverview overview)
    {
        if (overview.Network is not { } network)
        {
            return null;
        }

        if (network.Primary is not { } adapter)
        {
            return new DashboardTile(
                DashboardTileKind.Network, T(TextKeys.DashboardNetwork), T(TextKeys.DashboardNetworkNone), T(TextKeys.DashboardNetworkNoneDetail), RowLevel.Warning);
        }

        var detail = adapter.HasGateway
            ? T(TextKeys.DashboardNetworkDetail, adapter.Name, adapter.Gateway)
            : T(TextKeys.DashboardNetworkNoGateway, adapter.Name);
        return new DashboardTile(
            DashboardTileKind.Network, T(TextKeys.DashboardNetwork), adapter.IPv4Addresses[0], detail, adapter.HasGateway ? RowLevel.Normal : RowLevel.Warning);
    }

    // A PC without a battery gets no tile; the detailed list says there is none.
    private DashboardTile? Battery(PcOverview overview)
    {
        if (overview.Battery is not { Batteries.Count: > 0 } battery)
        {
            return null;
        }

        var state = battery.State switch
        {
            BatteryState.Charging => T(TextKeys.BatteryStateCharging),
            BatteryState.Discharging => T(TextKeys.BatteryStateDischarging),
            BatteryState.NotCharging => T(TextKeys.BatteryStateNotCharging),
            _ => T(TextKeys.BatteryStateUnknown),
        };
        var detail = battery.ChargePercent is { } charge
            ? T(TextKeys.DashboardBatteryDetail, charge.ToString("0", _culture), state)
            : T(TextKeys.DashboardBatteryDetailNoCharge, state);

        if (battery.HealthPercent is not { } health)
        {
            return new DashboardTile(DashboardTileKind.Battery, T(TextKeys.DashboardBattery), T(TextKeys.DashboardBatteryNoHealth), detail);
        }

        return new DashboardTile(
            DashboardTileKind.Battery,
            T(TextKeys.DashboardBattery),
            T(TextKeys.OverviewBatteryChargeValue, health.ToString("0", _culture)),
            detail,
            OverviewViewBuilder.HealthLevel(health),
            health / 100.0);
    }

    private DashboardTile? Restart(PcOverview overview)
    {
        if (overview.RestartPending is not { } pending)
        {
            return null;
        }

        return pending
            ? new DashboardTile(
                DashboardTileKind.Restart, T(TextKeys.DashboardRestart), T(TextKeys.DashboardRestartYes), T(TextKeys.DashboardRestartDetail), RowLevel.Warning)
            : new DashboardTile(
                DashboardTileKind.Restart, T(TextKeys.DashboardRestart), T(TextKeys.DashboardRestartNo), T(TextKeys.DashboardRestartNoDetail), RowLevel.Good);
    }
}
