namespace Vetrino.Core.Overview;

/// <summary>How a row should be highlighted.</summary>
public enum RowLevel
{
    Normal,
    Good,
    Warning,
}

/// <summary>
/// One line of the overview: a label and its value, already translated. A detail row belongs to the
/// row above it (for example one event of a finding) and is drawn smaller and indented in the window.
/// </summary>
public sealed record ViewRow(string Label, string Value, RowLevel Level = RowLevel.Normal, bool IsDetail = false);

/// <summary>
/// One block of a section that belongs together, for example one network adapter: a title and a main value
/// (the address) that stand out, an optional line below them, and the rest as rows. A group with a badge is
/// the one that matters most, and is drawn highlighted.
/// </summary>
public sealed record ViewGroup(string Title, string Value, string? Detail, IReadOnlyList<ViewRow> Rows, string? Badge = null);

/// <summary>
/// A titled group of rows. The window, the console and the HTML report all show these. A section with
/// <see cref="Groups"/> keeps the same information in <see cref="Rows"/>, one flat list for the console and for
/// the counts, while the window and the report draw the groups.
/// </summary>
public sealed record ViewSection(string Title, IReadOnlyList<ViewRow> Rows)
{
    /// <summary>The blocks drawn open, most important first.</summary>
    public IReadOnlyList<ViewGroup> Groups { get; init; } = [];

    /// <summary>Less important blocks, folded away in the window under <see cref="FoldedTitle"/>.</summary>
    public IReadOnlyList<ViewGroup> FoldedGroups { get; init; } = [];

    /// <summary>The heading of the folded blocks; set when <see cref="FoldedGroups"/> is not empty.</summary>
    public string? FoldedTitle { get; init; }
}
