namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string DashboardBattery = "Dashboard.Battery";
    public const string DashboardBatteryDetail = "Dashboard.Battery.Detail";
    public const string DashboardBatteryDetailNoCharge = "Dashboard.Battery.DetailNoCharge";
    public const string DashboardBatteryNoHealth = "Dashboard.Battery.NoHealth";
    public const string OverviewBattery = "Overview.Section.Battery";
    public const string OverviewBatteryNone = "Overview.Battery.None";
    public const string OverviewBatteryName = "Overview.Battery.Name";
    public const string OverviewBatteryManufacturer = "Overview.Battery.Manufacturer";
    public const string OverviewBatteryChemistry = "Overview.Battery.Chemistry";
    public const string OverviewBatteryDesign = "Overview.Battery.DesignCapacity";
    public const string OverviewBatteryFull = "Overview.Battery.FullCapacity";
    public const string OverviewBatteryHealth = "Overview.Battery.Health";
    public const string OverviewBatteryHealthValue = "Overview.Battery.HealthValue";
    public const string OverviewBatteryCharge = "Overview.Battery.Charge";
    public const string OverviewBatteryChargeValue = "Overview.Battery.ChargeValue";
    public const string OverviewBatteryStatus = "Overview.Battery.Status";
    public const string OverviewBatteryCycles = "Overview.Battery.Cycles";
    public const string OverviewBatteryCapacityValue = "Overview.Battery.CapacityValue";
    public const string BatteryStateCharging = "Battery.State.Charging";
    public const string BatteryStateDischarging = "Battery.State.Discharging";
    public const string BatteryStateNotCharging = "Battery.State.NotCharging";
    public const string BatteryStateUnknown = "Battery.State.Unknown";
    public const string BatteryChemistryLithiumIon = "Battery.Chemistry.LithiumIon";
    public const string BatteryChemistryLithiumPolymer = "Battery.Chemistry.LithiumPolymer";
    public const string BatteryChemistryNickelMetalHydride = "Battery.Chemistry.NickelMetalHydride";
    public const string BatteryChemistryNickelCadmium = "Battery.Chemistry.NickelCadmium";
    public const string BatteryChemistryLeadAcid = "Battery.Chemistry.LeadAcid";

    private static string[] BatteryKeys() =>
    [
        DashboardBattery,
        DashboardBatteryDetail,
        DashboardBatteryDetailNoCharge,
        DashboardBatteryNoHealth,
        OverviewBattery,
        OverviewBatteryNone,
        OverviewBatteryName,
        OverviewBatteryManufacturer,
        OverviewBatteryChemistry,
        OverviewBatteryDesign,
        OverviewBatteryFull,
        OverviewBatteryHealth,
        OverviewBatteryHealthValue,
        OverviewBatteryCharge,
        OverviewBatteryChargeValue,
        OverviewBatteryStatus,
        OverviewBatteryCycles,
        OverviewBatteryCapacityValue,
        BatteryStateCharging,
        BatteryStateDischarging,
        BatteryStateNotCharging,
        BatteryStateUnknown,
        BatteryChemistryLithiumIon,
        BatteryChemistryLithiumPolymer,
        BatteryChemistryNickelMetalHydride,
        BatteryChemistryNickelCadmium,
        BatteryChemistryLeadAcid,
    ];
}
