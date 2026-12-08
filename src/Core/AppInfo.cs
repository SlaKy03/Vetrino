using System.Reflection;

namespace Vetrino.Core;

/// <summary>
/// Basic information about the running application.
/// </summary>
public static class AppInfo
{
    /// <summary>Product name. Not translated.</summary>
    public const string Name = "Vetrino";

    /// <summary>Version shown to the user, for example "0.1.0" or "0.1.0-dev".</summary>
    public static string Version { get; } = ReadVersion(typeof(AppInfo).Assembly);

    internal static string ReadVersion(Assembly assembly)
    {
        var informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        return NormalizeVersion(informational, assembly.GetName().Version);
    }

    /// <summary>
    /// Removes the build metadata ("+commit") that the SDK appends to the
    /// informational version, falling back to the assembly version.
    /// </summary>
    internal static string NormalizeVersion(string? informational, Version? fallback)
    {
        if (!string.IsNullOrWhiteSpace(informational))
        {
            var plus = informational.IndexOf('+', StringComparison.Ordinal);
            return plus >= 0 ? informational[..plus] : informational;
        }

        return fallback?.ToString(3) ?? "0.0.0";
    }
}
