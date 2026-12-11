namespace Vetrino.Core.Settings;

/// <summary>
/// What the window is asked to show when it starts. Vetrino passes these to its own new copy when it starts again
/// with administrator rights, so the simulation switch and the open page are the same after the Windows prompt.
/// </summary>
public sealed record LaunchOptions(bool Simulation = false, string? Page = null)
{
    public const string SimulateSwitch = "--simulate";

    public const string PageSwitch = "--page";

    /// <summary>The pages of the window, by the name used on the command line.</summary>
    public static IReadOnlyList<string> Pages { get; } =
        ["overview", "events", "profiles", "updates", "repairs", "cleanup", "startup", "programs", "printers", "activity"];

    /// <summary>Reads the arguments. Anything unknown is ignored: a wrong argument never stops the window from opening.</summary>
    public static LaunchOptions Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        var simulation = false;
        string? page = null;
        for (var i = 0; i < arguments.Count; i++)
        {
            var argument = arguments[i];
            if (argument.Equals(SimulateSwitch, StringComparison.OrdinalIgnoreCase))
            {
                simulation = true;
            }
            else if (argument.Equals(PageSwitch, StringComparison.OrdinalIgnoreCase) && i + 1 < arguments.Count)
            {
                page = KnownPage(arguments[++i]) ?? page;
            }
        }

        return new LaunchOptions(simulation, page);
    }

    /// <summary>The arguments that give these options back when parsed.</summary>
    public IReadOnlyList<string> ToArguments()
    {
        var arguments = new List<string>();
        if (Simulation)
        {
            arguments.Add(SimulateSwitch);
        }

        if (KnownPage(Page) is { } page)
        {
            arguments.Add(PageSwitch);
            arguments.Add(page);
        }

        return arguments;
    }

    private static string? KnownPage(string? name) =>
        Pages.FirstOrDefault(p => p.Equals(name, StringComparison.OrdinalIgnoreCase));
}
