using System.Globalization;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Overview;

/// <summary>The tiles of the dashboard at the top of the overview.</summary>
public enum DashboardTileKind
{
    Computer,
    Windows,
    Uptime,
    Security,
    Disk,
    Startup,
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
        AddIfNotNull(tiles, Security(overview));
        AddIfNotNull(tiles, Disk(overview));
        AddIfNotNull(tiles, Startup(overview));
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

    private DashboardTile? Startup(PcOverview overview)
    {
        if (overview.Startup is not { } items)
        {
            return null;
        }

        return new DashboardTile(
            DashboardTileKind.Startup,
            T(TextKeys.DashboardStartup),
            T(TextKeys.DashboardStartupCount, items.Count),
            T(TextKeys.DashboardStartupEnabled, items.Count(i => i.IsEnabled)));
    }
}
