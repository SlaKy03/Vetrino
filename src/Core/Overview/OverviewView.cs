namespace Vetrino.Core.Overview;

/// <summary>How a row should be highlighted.</summary>
public enum RowLevel
{
    Normal,
    Good,
    Warning,
}

/// <summary>One line of the overview: a label and its value, already translated.</summary>
public sealed record ViewRow(string Label, string Value, RowLevel Level = RowLevel.Normal);

/// <summary>A titled group of rows. The window, the console and the HTML report all show these.</summary>
public sealed record ViewSection(string Title, IReadOnlyList<ViewRow> Rows);
