namespace Vetrino.Core.Programs;

/// <summary>Starts an uninstaller with its own window and waits until it and everything it started have ended.</summary>
public interface IUninstallerRunner
{
    /// <returns>The exit code of the uninstaller.</returns>
    int Run(string programPath, string arguments);

    /// <summary>
    /// Runs the uninstaller like <see cref="Run(string, string)"/>. <paramref name="isGone"/> says whether the program
    /// has left the list of installed programs: the wait for what the uninstaller started stops once it has (a browser
    /// it opened at the end is not waited for), and goes on a little while it has not (a copy of the uninstaller may
    /// still be working).
    /// </summary>
    int Run(string programPath, string arguments, Func<bool> isGone) => Run(programPath, arguments);
}
