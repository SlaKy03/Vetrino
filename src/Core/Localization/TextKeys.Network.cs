namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string DashboardNetwork = "Dashboard.Network";
    public const string DashboardNetworkDetail = "Dashboard.NetworkDetail";
    public const string DashboardNetworkNoGateway = "Dashboard.NetworkNoGateway";
    public const string DashboardNetworkNone = "Dashboard.NetworkNone";
    public const string DashboardNetworkNoneDetail = "Dashboard.NetworkNoneDetail";
    public const string DashboardRestart = "Dashboard.Restart";
    public const string DashboardRestartNo = "Dashboard.RestartNo";
    public const string DashboardRestartYes = "Dashboard.RestartYes";
    public const string DashboardRestartDetail = "Dashboard.RestartDetail";
    public const string DashboardRestartNoDetail = "Dashboard.RestartNoDetail";
    public const string OverviewNetwork = "Overview.Section.Network";
    public const string OverviewNetworkNone = "Overview.NetworkNone";
    public const string OverviewNetworkAdapter = "Overview.Network.Adapter";
    public const string OverviewIPv4 = "Overview.Network.IPv4";
    public const string OverviewGateway = "Overview.Network.Gateway";
    public const string OverviewDns = "Overview.Network.Dns";
    public const string OverviewMac = "Overview.Network.Mac";
    public const string OverviewDhcp = "Overview.Network.Dhcp";
    public const string OverviewSpeed = "Overview.Network.Speed";
    public const string OverviewSpeedValue = "Overview.Network.SpeedValue";
    public const string OverviewNetworkMain = "Overview.Network.Main";
    public const string OverviewNetworkVirtual = "Overview.Network.Virtual";
    public const string OverviewRestartPending = "Overview.RestartPending";

    private static string[] NetworkKeys() =>
    [
        DashboardNetwork,
        DashboardNetworkDetail,
        DashboardNetworkNoGateway,
        DashboardNetworkNone,
        DashboardNetworkNoneDetail,
        DashboardRestart,
        DashboardRestartNo,
        DashboardRestartYes,
        DashboardRestartDetail,
        DashboardRestartNoDetail,
        OverviewNetwork,
        OverviewNetworkNone,
        OverviewNetworkAdapter,
        OverviewIPv4,
        OverviewGateway,
        OverviewDns,
        OverviewMac,
        OverviewDhcp,
        OverviewSpeed,
        OverviewSpeedValue,
        OverviewNetworkMain,
        OverviewNetworkVirtual,
        OverviewRestartPending,
    ];
}
