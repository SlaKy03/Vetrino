using System.Globalization;
using Vetrino.Core.Events;

namespace Vetrino.Cli;

/// <summary>Reads the value of <c>--days</c>: a whole number of days to look back.</summary>
internal static class DaysOption
{
    public static bool TryParse(string? value, out int days) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out days)
        && days is >= EventAnalyzer.MinDays and <= EventAnalyzer.MaxDays;
}
