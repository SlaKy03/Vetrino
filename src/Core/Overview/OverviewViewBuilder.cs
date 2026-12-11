using System.Globalization;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Overview;

/// <summary>
/// Turns a <see cref="PcOverview"/> into translated sections and rows. This is the
/// only place that decides what is shown and what counts as a warning.
/// </summary>
public sealed class OverviewViewBuilder(CultureInfo? culture = null)
{
    /// <summary>A volume with less free space than this share is highlighted.</summary>
    internal const double LowFreeSpaceShare = 0.10;

    private readonly CultureInfo _culture = culture ?? CultureInfo.CurrentUICulture;

    public IReadOnlyList<ViewSection> Build(PcOverview overview)
    {
        ArgumentNullException.ThrowIfNull(overview);

        return
        [
            Section(TextKeys.OverviewComputer, OverviewSection.Computer, overview, ComputerRows(overview)),
            Section(TextKeys.OverviewWindows, OverviewSection.Windows, overview, WindowsRows(overview)),
            .. NetworkSection(overview),
            .. BatterySection(overview),
            Section(TextKeys.OverviewHardware, OverviewSection.Hardware, overview, HardwareRows(overview)),
            Section(TextKeys.OverviewMemory, OverviewSection.Memory, overview, MemoryRows(overview)),
            Section(TextKeys.OverviewDisks, OverviewSection.Disks, overview, DiskRows(overview)),
            Section(TextKeys.OverviewSecurity, OverviewSection.Security, overview, SecurityRows(overview)),
            Section(TextKeys.OverviewStartup, OverviewSection.Startup, overview, StartupRows(overview)),
        ];
    }

    // A source that cannot read the network leaves the section out; one that failed shows why.
    private IEnumerable<ViewSection> NetworkSection(PcOverview overview)
    {
        if (overview.Network is not null || overview.Problems.Any(p => p.Section == OverviewSection.Network))
        {
            yield return NetworkOf(overview);
        }
    }

    private ViewSection NetworkOf(PcOverview overview)
    {
        if (overview.Network is not { } network)
        {
            return Section(TextKeys.OverviewNetwork, OverviewSection.Network, overview, null);
        }

        if (network.Adapters.Count == 0)
        {
            return Section(TextKeys.OverviewNetwork, OverviewSection.Network, overview, [new ViewRow(T(TextKeys.OverviewNetworkAdapter), T(TextKeys.OverviewNetworkNone))]);
        }

        // One block per adapter: the main connection first, then the other cards, then the virtual adapters (VMware,
        // Hyper-V, VPN), which the window folds away. The flat rows carry the same facts, in the same order, for the console.
        var primary = network.Primary!;
        var others = network.Adapters.Where(a => !ReferenceEquals(a, primary)).ToList();
        var shown = new List<NetworkAdapterInfo> { primary };
        shown.AddRange(others.Where(a => !a.IsVirtual));
        var folded = others.Where(a => a.IsVirtual).ToList();

        // With one adapter, or no gateway anywhere, there is no "main" connection worth pointing at.
        var markPrimary = network.Adapters.Count > 1 && primary.HasGateway;

        var rows = new List<ViewRow>();
        foreach (var adapter in shown.Concat(folded))
        {
            rows.Add(new ViewRow(T(TextKeys.OverviewNetworkAdapter), AdapterName(adapter)));
            rows.Add(new ViewRow(T(TextKeys.OverviewIPv4), string.Join(", ", adapter.IPv4Addresses)));
            rows.AddRange(AdapterDetails(adapter));
        }

        var section = new ViewSection(T(TextKeys.OverviewNetwork), rows)
        {
            Groups = [.. shown.Select(a => AdapterGroup(a, markPrimary && ReferenceEquals(a, primary)))],
            FoldedGroups = [.. folded.Select(a => AdapterGroup(a, false))],
        };

        return folded.Count == 0
            ? section
            : section with { FoldedTitle = T(TextKeys.OverviewNetworkVirtual, folded.Count) };
    }

    private static string AdapterName(NetworkAdapterInfo adapter) =>
        adapter.Name == adapter.Description ? adapter.Name : $"{adapter.Name} ({adapter.Description})";

    private ViewGroup AdapterGroup(NetworkAdapterInfo adapter, bool main) => new(
        adapter.Name,
        string.Join(", ", adapter.IPv4Addresses),
        adapter.Name == adapter.Description ? null : adapter.Description,
        AdapterDetails(adapter),
        main ? T(TextKeys.OverviewNetworkMain) : null);

    // What follows the name and the address of an adapter, from the most to the least useful when looking for a fault.
    private List<ViewRow> AdapterDetails(NetworkAdapterInfo adapter)
    {
        var rows = new List<ViewRow>();
        AddIfPresent(rows, T(TextKeys.OverviewGateway), adapter.Gateway);
        AddIfPresent(rows, T(TextKeys.OverviewDns), string.Join(", ", adapter.DnsServers));
        if (!string.IsNullOrWhiteSpace(adapter.MacAddress))
        {
            // A detail row: the window shows it in the quiet line under the name, not among the main figures.
            rows.Add(new ViewRow(T(TextKeys.OverviewMac), adapter.MacAddress.Trim(), IsDetail: true));
        }

        if (adapter.DhcpEnabled is { } dhcp)
        {
            rows.Add(new ViewRow(T(TextKeys.OverviewDhcp), YesNo(dhcp)));
        }

        if (adapter.SpeedBitsPerSecond is { } speed)
        {
            rows.Add(new ViewRow(T(TextKeys.OverviewSpeed), T(TextKeys.OverviewSpeedValue, (speed / 1_000_000).ToString("N0", _culture))));
        }

        return rows;
    }

    // A source that cannot read the battery leaves the section out; a PC without one says so in one line.
    private IEnumerable<ViewSection> BatterySection(PcOverview overview)
    {
        if (overview.Battery is not null || overview.Problems.Any(p => p.Section == OverviewSection.Battery))
        {
            yield return Section(TextKeys.OverviewBattery, OverviewSection.Battery, overview, BatteryRows(overview));
        }
    }

    internal const int WornHealthPercent = 60;
    internal const int GoodHealthPercent = 80;

    private List<ViewRow>? BatteryRows(PcOverview overview)
    {
        if (overview.Battery is not { } battery)
        {
            return null;
        }

        if (battery.Batteries.Count == 0)
        {
            return [new ViewRow(T(TextKeys.OverviewBatteryName), T(TextKeys.OverviewBatteryNone))];
        }

        var rows = new List<ViewRow>();
        foreach (var unit in battery.Batteries)
        {
            AddIfPresent(rows, T(TextKeys.OverviewBatteryName), unit.Name);
            AddIfPresent(rows, T(TextKeys.OverviewBatteryManufacturer), unit.Manufacturer);
            if (unit.Chemistry is { } code)
            {
                var key = BatteryChemistry.KeyFor(code);
                rows.Add(new ViewRow(T(TextKeys.OverviewBatteryChemistry), key is null ? code : T(key)));
            }

            if (unit.DesignCapacityMilliwattHours is { } design)
            {
                rows.Add(new ViewRow(T(TextKeys.OverviewBatteryDesign), WattHours(design)));
            }

            if (unit.FullChargeCapacityMilliwattHours is { } full)
            {
                rows.Add(new ViewRow(T(TextKeys.OverviewBatteryFull), WattHours(full)));
            }

            if (unit.HealthPercent is { } health)
            {
                rows.Add(new ViewRow(T(TextKeys.OverviewBatteryHealth), T(TextKeys.OverviewBatteryHealthValue, health.ToString("0", _culture)), HealthLevel(health)));
            }

            if (unit.ChargePercent is { } charge)
            {
                rows.Add(new ViewRow(T(TextKeys.OverviewBatteryCharge), T(TextKeys.OverviewBatteryChargeValue, charge.ToString("0", _culture))));
            }

            rows.Add(new ViewRow(T(TextKeys.OverviewBatteryStatus), StateText(unit.State)));
            if (unit.CycleCount is { } cycles)
            {
                rows.Add(new ViewRow(T(TextKeys.OverviewBatteryCycles), cycles.ToString("N0", _culture)));
            }
        }

        return rows;
    }

    internal static RowLevel HealthLevel(int healthPercent) =>
        healthPercent < WornHealthPercent ? RowLevel.Warning : healthPercent >= GoodHealthPercent ? RowLevel.Good : RowLevel.Normal;

    private string WattHours(long milliwattHours) =>
        T(TextKeys.OverviewBatteryCapacityValue, (milliwattHours / 1000.0).ToString("N1", _culture));

    private string StateText(BatteryState state) => T(state switch
    {
        BatteryState.Charging => TextKeys.BatteryStateCharging,
        BatteryState.Discharging => TextKeys.BatteryStateDischarging,
        BatteryState.NotCharging => TextKeys.BatteryStateNotCharging,
        _ => TextKeys.BatteryStateUnknown,
    });

    private string T(string key, params object?[] args) =>
        args.Length == 0 ? Text.Get(key, _culture) : string.Format(_culture, Text.Get(key, _culture), args);

    private string Size(long bytes) => ByteSize.Format(bytes, _culture);

    private string Date(DateTimeOffset value) => value.ToString("g", _culture);

    private ViewSection Section(string titleKey, OverviewSection section, PcOverview overview, IReadOnlyList<ViewRow>? rows)
    {
        if (rows is not null)
        {
            return new ViewSection(T(titleKey), rows);
        }

        var reason = overview.Problems.FirstOrDefault(p => p.Section == section)?.Message;
        var value = string.IsNullOrWhiteSpace(reason) ? T(TextKeys.OverviewNotRead) : T(TextKeys.OverviewNotReadBecause, reason);
        return new ViewSection(T(titleKey), [new ViewRow(T(TextKeys.OverviewNotAvailable), value, RowLevel.Warning)]);
    }

    private string YesNo(bool value) => T(value ? TextKeys.OverviewYes : TextKeys.OverviewNo);

    private static void AddIfPresent(List<ViewRow> rows, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            rows.Add(new ViewRow(label, value.Trim()));
        }
    }

    private List<ViewRow>? ComputerRows(PcOverview overview)
    {
        if (overview.Computer is not { } c)
        {
            return null;
        }

        var rows = new List<ViewRow> { new(T(TextKeys.OverviewName), c.Name), new(T(TextKeys.OverviewUser), c.UserName) };
        rows.Add(new ViewRow(T(TextKeys.OverviewAdministrator), YesNo(c.IsAdministrator)));
        AddIfPresent(rows, T(TextKeys.OverviewDomain), c.Domain);
        AddIfPresent(rows, T(TextKeys.OverviewManufacturer), c.Manufacturer);
        AddIfPresent(rows, T(TextKeys.OverviewModel), c.Model);
        AddIfPresent(rows, T(TextKeys.OverviewSerialNumber), c.SerialNumber);
        return rows;
    }

    private List<ViewRow>? WindowsRows(PcOverview overview)
    {
        if (overview.Windows is not { } w)
        {
            return null;
        }

        var rows = new List<ViewRow> { new(T(TextKeys.OverviewEdition), w.ProductName) };
        AddIfPresent(rows, T(TextKeys.OverviewVersion), w.DisplayVersion);
        rows.Add(new ViewRow(T(TextKeys.OverviewBuild), w.Build));
        rows.Add(new ViewRow(T(TextKeys.OverviewArchitecture), w.Architecture));
        if (w.InstalledOn is { } installed)
        {
            rows.Add(new ViewRow(T(TextKeys.OverviewInstalled), Date(installed)));
        }

        rows.Add(new ViewRow(T(TextKeys.OverviewLastBoot), Date(w.LastBoot)));
        var uptime = overview.CollectedAt - w.LastBoot;
        if (uptime > TimeSpan.Zero)
        {
            rows.Add(new ViewRow(T(TextKeys.OverviewUptime), T(TextKeys.OverviewUptimeFormat, (int)uptime.TotalDays, uptime.Hours, uptime.Minutes)));
        }

        if (overview.RestartPending is { } restart)
        {
            rows.Add(new ViewRow(T(TextKeys.OverviewRestartPending), YesNo(restart), restart ? RowLevel.Warning : RowLevel.Normal));
        }

        return rows;
    }

    private List<ViewRow>? HardwareRows(PcOverview overview)
    {
        if (overview.Hardware is not { } h)
        {
            return null;
        }

        var rows = new List<ViewRow>();
        foreach (var cpu in h.Processors)
        {
            var speed = cpu.MaxMegahertz is { } mhz ? $", {(mhz / 1000.0).ToString("0.0#", _culture)} GHz" : string.Empty;
            rows.Add(new ViewRow(T(TextKeys.OverviewProcessor), T(TextKeys.OverviewProcessorDetail, cpu.Name.Trim(), cpu.Cores, cpu.LogicalProcessors) + speed));
        }

        var board = string.Join(' ', new[] { h.BoardManufacturer, h.BoardModel }.Where(s => !string.IsNullOrWhiteSpace(s)));
        AddIfPresent(rows, T(TextKeys.OverviewMotherboard), board);

        var bios = h.BiosVersion;
        if (h.BiosDate is { } date)
        {
            bios = string.IsNullOrWhiteSpace(bios) ? date.ToString("d", _culture) : $"{bios.Trim()} ({date.ToString("d", _culture)})";
        }

        AddIfPresent(rows, T(TextKeys.OverviewBios), bios);
        foreach (var gpu in h.Graphics)
        {
            var driver = string.IsNullOrWhiteSpace(gpu.DriverVersion) ? string.Empty : T(TextKeys.OverviewDriver, gpu.DriverVersion.Trim());
            rows.Add(new ViewRow(T(TextKeys.OverviewGraphics), (gpu.Name.Trim() + driver).Trim()));
        }

        return rows;
    }

    private List<ViewRow>? MemoryRows(PcOverview overview)
    {
        if (overview.Memory is not { } m)
        {
            return null;
        }

        var rows = new List<ViewRow>
        {
            new(T(TextKeys.OverviewInstalledMemory), Size(m.TotalBytes)),
            new(T(TextKeys.OverviewAvailableMemory), Size(m.AvailableBytes)),
        };
        foreach (var module in m.Modules)
        {
            var parts = new List<string> { Size(module.CapacityBytes) };
            if (module.SpeedMegahertz is { } speed and > 0)
            {
                parts.Add($"{speed} MHz");
            }

            if (!string.IsNullOrWhiteSpace(module.Manufacturer))
            {
                parts.Add(module.Manufacturer.Trim());
            }

            var label = string.IsNullOrWhiteSpace(module.Slot) ? T(TextKeys.OverviewModule) : T(TextKeys.OverviewModuleSlot, module.Slot.Trim());
            rows.Add(new ViewRow(label, string.Join(", ", parts)));
        }

        return rows;
    }

    private List<ViewRow>? DiskRows(PcOverview overview)
    {
        if (overview.Disks is not { } d)
        {
            return null;
        }

        var rows = new List<ViewRow>();
        foreach (var disk in d.Physical)
        {
            var parts = new List<string> { Size(disk.SizeBytes) };
            parts.AddRange(new[] { disk.MediaType, disk.BusType }.OfType<string>().Where(s => !string.IsNullOrWhiteSpace(s)));
            parts.Add(T(HealthKey(disk.Health)));
            var level = disk.Health switch
            {
                DiskHealth.Healthy => RowLevel.Good,
                DiskHealth.Unknown => RowLevel.Normal,
                _ => RowLevel.Warning,
            };
            rows.Add(new ViewRow(T(TextKeys.OverviewDisk, disk.Number), $"{disk.Model.Trim()}, {string.Join(", ", parts)}", level));
        }

        foreach (var volume in d.Volumes)
        {
            var name = string.IsNullOrWhiteSpace(volume.Label) ? volume.Root : $"{volume.Root} ({volume.Label.Trim()})";
            var low = volume.TotalBytes > 0 && (double)volume.FreeBytes / volume.TotalBytes < LowFreeSpaceShare;
            var value = T(TextKeys.OverviewVolumeDetail, volume.FileSystem, Size(volume.FreeBytes), Size(volume.TotalBytes));
            rows.Add(new ViewRow(name, value, low ? RowLevel.Warning : RowLevel.Normal));
        }

        return rows;
    }

    private static string HealthKey(DiskHealth health) => health switch
    {
        DiskHealth.Healthy => TextKeys.OverviewHealthHealthy,
        DiskHealth.Warning => TextKeys.OverviewHealthWarning,
        DiskHealth.Unhealthy => TextKeys.OverviewHealthUnhealthy,
        _ => TextKeys.OverviewHealthUnknown,
    };

    private List<ViewRow>? StartupRows(PcOverview overview)
    {
        if (overview.Startup is not { } items)
        {
            return null;
        }

        if (items.Count == 0)
        {
            return [new ViewRow(T(TextKeys.OverviewStartupItems), T(TextKeys.OverviewNone))];
        }

        return
        [
            .. items.Select(item => new ViewRow(
                item.Name,
                item.IsEnabled ? item.Command : T(TextKeys.OverviewStartupDisabled, item.Command))),
        ];
    }

    private List<ViewRow>? SecurityRows(PcOverview overview)
    {
        if (overview.Security is not { } checks)
        {
            return null;
        }

        return
        [
            .. checks.Select(check =>
            {
                var message = T(SecurityMessageKey(check));
                var value = string.IsNullOrWhiteSpace(check.Detail) ? message : $"{message} ({check.Detail.Trim()})";
                var level = check.Status switch
                {
                    SecurityStatus.Ok => RowLevel.Good,
                    SecurityStatus.Warning => RowLevel.Warning,
                    _ => RowLevel.Normal,
                };
                return new ViewRow(T(SecurityNameKey(check.Kind)), value, level);
            }),
        ];
    }

    internal static string SecurityNameKey(SecurityCheckKind kind) => kind switch
    {
        SecurityCheckKind.Antivirus => TextKeys.SecurityAntivirus,
        SecurityCheckKind.Firewall => TextKeys.SecurityFirewall,
        SecurityCheckKind.UserAccountControl => TextKeys.SecurityUac,
        SecurityCheckKind.SecureBoot => TextKeys.SecuritySecureBoot,
        SecurityCheckKind.Tpm => TextKeys.SecurityTpm,
        SecurityCheckKind.BitLocker => TextKeys.SecurityBitLocker,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private static string SecurityMessageKey(SecurityCheck check) => (check.Kind, check.Status) switch
    {
        (SecurityCheckKind.Antivirus, SecurityStatus.Ok) => TextKeys.SecurityAntivirusOk,
        (SecurityCheckKind.Antivirus, SecurityStatus.Warning) => TextKeys.SecurityAntivirusWarning,
        (SecurityCheckKind.Firewall, SecurityStatus.Ok) => TextKeys.SecurityFirewallOk,
        (SecurityCheckKind.Firewall, SecurityStatus.Warning) => TextKeys.SecurityFirewallWarning,
        (SecurityCheckKind.UserAccountControl, SecurityStatus.Ok) => TextKeys.SecurityUacOk,
        (SecurityCheckKind.UserAccountControl, SecurityStatus.Warning) => TextKeys.SecurityUacWarning,
        (SecurityCheckKind.SecureBoot, SecurityStatus.Ok) => TextKeys.SecuritySecureBootOk,
        (SecurityCheckKind.SecureBoot, SecurityStatus.Warning) => TextKeys.SecuritySecureBootWarning,
        (SecurityCheckKind.Tpm, SecurityStatus.Ok) => TextKeys.SecurityTpmOk,
        (SecurityCheckKind.Tpm, SecurityStatus.Warning) => TextKeys.SecurityTpmWarning,
        (SecurityCheckKind.BitLocker, SecurityStatus.Ok) => TextKeys.SecurityBitLockerOk,
        (SecurityCheckKind.BitLocker, SecurityStatus.Warning) => TextKeys.SecurityBitLockerWarning,
        _ => TextKeys.SecurityUnknown,
    };
}
