namespace Vetrino.Core.Overview;

/// <summary>What the battery is doing right now.</summary>
public enum BatteryState
{
    Unknown,
    Charging,
    Discharging,

    /// <summary>On mains power and not charging, usually because the battery is full.</summary>
    NotCharging,
}

/// <summary>
/// One battery of a laptop or tablet. Capacities are in milliwatt-hours; a value is <c>null</c> when the
/// battery or its driver does not report it.
/// </summary>
/// <param name="Name">Name the battery reports, for example a model code.</param>
/// <param name="Manufacturer">Maker of the battery.</param>
/// <param name="Chemistry">Technical code such as "LION"; see <see cref="BatteryChemistry"/>.</param>
/// <param name="DesignCapacityMilliwattHours">Capacity when the battery was new.</param>
/// <param name="FullChargeCapacityMilliwattHours">What the battery holds when full today.</param>
/// <param name="CurrentCapacityMilliwattHours">What it holds now.</param>
/// <param name="CycleCount">Charge cycles, or <c>null</c> when not reported (many batteries report 0).</param>
public sealed record BatteryUnit(
    string? Name,
    string? Manufacturer,
    string? Chemistry,
    long? DesignCapacityMilliwattHours,
    long? FullChargeCapacityMilliwattHours,
    long? CurrentCapacityMilliwattHours,
    int? CycleCount,
    BatteryState State)
{
    /// <summary>How much of the original capacity is left, 0 to 100, or <c>null</c> when it cannot be worked out.</summary>
    public int? HealthPercent => Share(FullChargeCapacityMilliwattHours, DesignCapacityMilliwattHours);

    /// <summary>The charge level, 0 to 100, or <c>null</c> when it cannot be worked out.</summary>
    public int? ChargePercent => Share(CurrentCapacityMilliwattHours, FullChargeCapacityMilliwattHours);

    private static int? Share(long? part, long? whole)
    {
        if (part is not { } p || whole is not { } w || w <= 0 || p < 0)
        {
            return null;
        }

        return (int)Math.Clamp(Math.Round(p * 100.0 / w), 0, 100);
    }
}

/// <summary>The batteries of the PC. The list is empty on a PC without one, such as a desktop. Read-only.</summary>
public sealed record BatteryInfo(IReadOnlyList<BatteryUnit> Batteries)
{
    /// <summary>Health of all batteries together, weighted by capacity, or <c>null</c> when no battery reports both capacities.</summary>
    public int? HealthPercent
    {
        get
        {
            var known = Batteries
                .Where(b => b.DesignCapacityMilliwattHours is > 0 && b.FullChargeCapacityMilliwattHours is not null)
                .ToList();
            if (known.Count == 0)
            {
                return null;
            }

            var design = known.Sum(b => b.DesignCapacityMilliwattHours!.Value);
            var full = known.Sum(b => b.FullChargeCapacityMilliwattHours!.Value);
            return (int)Math.Clamp(Math.Round(full * 100.0 / design), 0, 100);
        }
    }

    /// <summary>Charge of all batteries together, or <c>null</c> when none reports it.</summary>
    public int? ChargePercent
    {
        get
        {
            var known = Batteries
                .Where(b => b.FullChargeCapacityMilliwattHours is > 0 && b.CurrentCapacityMilliwattHours is not null)
                .ToList();
            if (known.Count == 0)
            {
                return null;
            }

            var full = known.Sum(b => b.FullChargeCapacityMilliwattHours!.Value);
            var current = known.Sum(b => b.CurrentCapacityMilliwattHours!.Value);
            return (int)Math.Clamp(Math.Round(current * 100.0 / full), 0, 100);
        }
    }

    /// <summary>The state of the first battery that reports one.</summary>
    public BatteryState State => Batteries.Select(b => b.State).FirstOrDefault(s => s != BatteryState.Unknown);
}

/// <summary>Names for the chemistry codes batteries report.</summary>
public static class BatteryChemistry
{
    /// <summary>The text key for a code, or <c>null</c> when the code is not one of the usual five.</summary>
    public static string? KeyFor(string? code) => code?.Trim().ToUpperInvariant() switch
    {
        "LION" => Localization.TextKeys.BatteryChemistryLithiumIon,
        "LIP" => Localization.TextKeys.BatteryChemistryLithiumPolymer,
        "NIMH" => Localization.TextKeys.BatteryChemistryNickelMetalHydride,
        "NICD" => Localization.TextKeys.BatteryChemistryNickelCadmium,
        "PBAC" => Localization.TextKeys.BatteryChemistryLeadAcid,
        _ => null,
    };
}
