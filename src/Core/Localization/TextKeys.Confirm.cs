namespace Vetrino.Core.Localization;

public static partial class TextKeys
{
    public const string ConfirmIrreversibleTitle = "Confirm.Irreversible.Title";
    public const string ConfirmIrreversibleUnderstand = "Confirm.Irreversible.Understand";
    public const string ConfirmIrreversibleMark = "Confirm.Irreversible.Mark";
    public const string PrintersPurgeWarning = "Printers.PurgeWarning";
    public const string PrintersPurgeSharedWarning = "Printers.PurgeSharedWarning";
    public const string CleanupBinWarning = "Cleanup.Bin.Warning";

    private static string[] ConfirmKeys() =>
    [
        ConfirmIrreversibleTitle,
        ConfirmIrreversibleUnderstand,
        ConfirmIrreversibleMark,
        PrintersPurgeWarning,
        PrintersPurgeSharedWarning,
        CleanupBinWarning,
    ];
}
