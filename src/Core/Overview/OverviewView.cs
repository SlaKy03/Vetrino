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

/// <summary>A titled group of rows. The window, the console and the HTML report all show these.</summary>
public sealed record ViewSection(string Title, IReadOnlyList<ViewRow> Rows);
