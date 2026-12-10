using Vetrino.Core.Repairs;

namespace Vetrino.App.Views;

/// <summary>One Segoe Fluent Icons glyph per repair, the same on the overview and on the Repairs page.</summary>
internal static class RepairIcons
{
    public const string FontFamily = "Segoe Fluent Icons, Segoe MDL2 Assets";

    public static string Glyph(RepairId id) => id switch
    {
        RepairId.RestorePoint => "",
        RepairId.SystemFiles => "",
        RepairId.ComponentStore => "",
        RepairId.WindowsUpdate => "",
        RepairId.DnsCache => "",
        RepairId.Network => "",
        RepairId.TempFiles => "",
        _ => "",
    };
}
