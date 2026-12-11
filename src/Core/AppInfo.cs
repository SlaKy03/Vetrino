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
    /// Splits a version such as "0.2.0-dev" into its number ("0.2.0") and its pre-release label ("dev").
    /// The label is <see langword="null"/> for a release, so the window can show it only on builds that are not one.
    /// </summary>
    public static (string Number, string? PreRelease) SplitVersion(string version)
    {
        ArgumentNullException.ThrowIfNull(version);

        var dash = version.IndexOf('-', StringComparison.Ordinal);
        if (dash < 0)
        {
            return (version, null);
        }

        var label = version[(dash + 1)..];
        return (version[..dash], label.Length == 0 ? null : label);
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
