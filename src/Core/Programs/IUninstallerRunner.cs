namespace Vetrino.Core.Programs;

/// <summary>Starts an uninstaller with its own window and waits until it and everything it started have ended.</summary>
public interface IUninstallerRunner
{
    /// <returns>The exit code of the uninstaller.</returns>
    int Run(string programPath, string arguments);
}
