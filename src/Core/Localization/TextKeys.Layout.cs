namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string SummaryAttention = "Summary.Attention";
    public const string SummaryFine = "Summary.Fine";
    public const string SummaryItems = "Summary.Items";
    public const string SectionHeader = "Section.Header";
    public const string SectionHeaderAttention = "Section.HeaderAttention";
    public const string RepairsOutputFull = "Repairs.OutputFull";
    public const string NavGroupDiagnose = "Nav.GroupDiagnose";
    public const string NavGroupFix = "Nav.GroupFix";
    public const string NavGroupHistory = "Nav.GroupHistory";
    public const string RepairsAvailable = "Repairs.Available";

    private static string[] LayoutKeys() =>
    [
        SummaryAttention,
        SummaryFine,
        SummaryItems,
        SectionHeader,
        SectionHeaderAttention,
        RepairsOutputFull,
        NavGroupDiagnose,
        NavGroupFix,
        NavGroupHistory,
        RepairsAvailable,
    ];
}
