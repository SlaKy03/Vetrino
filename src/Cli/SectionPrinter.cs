using Vetrino.Core.Overview;

namespace Vetrino.Cli;

/// <summary>Prints view sections as plain text, marking good rows and warnings.</summary>
internal static class SectionPrinter
{
    public static void Print(TextWriter output, IEnumerable<ViewSection> sections)
    {
        foreach (var section in sections)
        {
            output.WriteLine(section.Title);
            foreach (var row in section.Rows)
            {
                var mark = row.Level switch
                {
                    RowLevel.Good => "[ok]",
                    RowLevel.Warning => "[!] ",
                    _ => "    ",
                };
                output.WriteLine($"  {mark} {row.Label}: {row.Value}");
            }

            output.WriteLine();
        }
    }
}
