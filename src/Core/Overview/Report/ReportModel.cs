namespace Vetrino.Core.Overview.Report;

/// <summary>How the text of a table cell is drawn.</summary>
internal enum ReportCellKind
{
    Text,

    /// <summary>Aligned to the right, digits of the same width.</summary>
    Number,

    /// <summary>A path or a command: monospaced, broken anywhere when it is too long.</summary>
    Code,

    /// <summary>A share of something used, with a bar (<see cref="ReportCell.Fraction"/>).</summary>
    Usage,
}

/// <summary>One cell of a table. A cell that is not <see cref="RowLevel.Normal"/> also says so in words, never by colour alone.</summary>
internal sealed record ReportCell(string Text, RowLevel Level = RowLevel.Normal, ReportCellKind Kind = ReportCellKind.Text, double? Fraction = null);

internal sealed record ReportColumn(string Title, bool Numeric = false);

/// <summary>One piece of a section of the report.</summary>
internal abstract record ReportBlock;

/// <summary>Labels and values, one pair per line.</summary>
internal sealed record RowsBlock(IReadOnlyList<ViewRow> Rows) : ReportBlock;

/// <summary>A real table, with a header row.</summary>
internal sealed record TableBlock(string? Caption, IReadOnlyList<ReportColumn> Columns, IReadOnlyList<IReadOnlyList<ReportCell>> Rows) : ReportBlock;

/// <summary>One block per member of a group, such as one per network adapter; the folded ones follow under their own heading.</summary>
internal sealed record GroupsBlock(IReadOnlyList<ViewGroup> Open, IReadOnlyList<ViewGroup> Folded, string? FoldedTitle) : ReportBlock;

/// <param name="Attention">How many of its rows need attention.</param>
/// <param name="Wide">Takes the whole width; a part that is not wide shares the row with the one next to it.</param>
internal sealed record ReportPart(string Title, int Attention, IReadOnlyList<ReportBlock> Blocks, bool Wide = true);

/// <summary>An item of the list at the top: what needs attention and in which section.</summary>
internal sealed record ReportWarning(string Section, string Label, string Value);

/// <summary>Everything the page shows, already translated; the writer only turns it into HTML.</summary>
internal sealed record ReportDocument(
    string WindowTitle,
    string Heading,
    string ComputerName,
    string? Subtitle,
    string Generated,
    IReadOnlyList<ReportWarning> Warnings,
    IReadOnlyList<DashboardTile> Tiles,
    IReadOnlyList<ReportPart> Parts);
