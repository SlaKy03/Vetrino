using System.Text.RegularExpressions;

namespace Vetrino.Core.Programs;

/// <summary>
/// The program that removes an installed program and its arguments, read from the registry. MSI packages
/// are always removed with <c>msiexec.exe /x {code}</c> from the Windows folder, whatever their
/// UninstallString says; other programs run their own uninstaller, interactively, as Windows does.
/// </summary>
/// <param name="Program">Full path of the uninstaller, or a bare name of a Windows tool such as <c>msiexec.exe</c>.</param>
/// <param name="Arguments">Its arguments.</param>
/// <param name="IsWindowsInstaller">True for <c>msiexec.exe /x</c>.</param>
public sealed partial record UninstallCommand(string Program, string Arguments, bool IsWindowsInstaller)
{
    private const string Msiexec = "msiexec.exe";

    [GeneratedRegex(@"\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\}", RegexOptions.CultureInvariant)]
    private static partial Regex ProductCode();

    /// <summary>The command for a program, or null when its UninstallString cannot be read as a program and arguments.</summary>
    public static UninstallCommand? For(InstalledProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);

        // An MSI package: its product code is the key name or appears in the command.
        var text = program.UninstallString.Trim();
        var usesMsiexec = text.Contains(Msiexec, StringComparison.OrdinalIgnoreCase) || text.StartsWith("msiexec ", StringComparison.OrdinalIgnoreCase);
        if (program.IsWindowsInstaller || usesMsiexec)
        {
            var code = ProductCode().Match(program.Key) is { Success: true } fromKey ? fromKey.Value
                : ProductCode().Match(text) is { Success: true } fromText ? fromText.Value
                : null;
            return code is null ? null : new UninstallCommand(Msiexec, $"/x {code.ToUpperInvariant()}", true);
        }

        return Parse(text);
    }

    /// <summary>
    /// Splits a command line into program and arguments: <c>"C:\A B\unins000.exe" /x</c> and
    /// <c>C:\A B\uninstall.exe /x</c> both give the program path. Environment variables are expanded.
    /// Only <c>.exe</c> programs are accepted: scripts and shortcuts are refused.
    /// </summary>
    public static UninstallCommand? Parse(string? commandLine) => Parse(commandLine, File.Exists);

    /// <summary>
    /// As <see cref="Parse(string?)"/>. An unquoted path with ".exe" in a folder name is split as Windows
    /// does: at the first ".exe" that names a file that exists, otherwise at the first one.
    /// </summary>
    internal static UninstallCommand? Parse(string? commandLine, Func<string, bool> exists)
    {
        var text = Environment.ExpandEnvironmentVariables(commandLine ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return null;
        }

        string program;
        string arguments;
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            if (end < 0)
            {
                return null;
            }

            program = text[1..end];
            arguments = text[(end + 1)..];
        }
        else
        {
            var ends = ExeEnds(text).ToList();
            var end = ends.Count == 0 ? -1 : ends.FirstOrDefault(e => exists(text[..e]), ends[0]);
            if (end < 0)
            {
                return null;
            }

            program = text[..end];
            arguments = text[end..];
        }

        program = program.Trim();
        return program.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? new UninstallCommand(program, arguments.Trim(), false)
            : null;
    }

    // Every place right after ".exe" followed by a space or the end: paths may contain spaces.
    private static IEnumerable<int> ExeEnds(string text)
    {
        for (var at = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(".exe", at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var after = at + 4;
            if (after == text.Length || char.IsWhiteSpace(text[after]))
            {
                yield return after;
            }
        }
    }

    /// <summary>
    /// The full path to run: a full path as it is, a bare name only from the Windows system folder
    /// (<c>msiexec.exe</c>, <c>rundll32.exe</c>), never from the current folder or the PATH.
    /// </summary>
    public string Resolve(string systemDirectory)
    {
        if (Path.IsPathFullyQualified(Program))
        {
            return Program;
        }

        return Program.IndexOfAny(['\\', '/']) >= 0 ? string.Empty : Path.Combine(systemDirectory, Program);
    }
}
