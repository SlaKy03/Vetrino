namespace Vetrino.Core.Overview.Windows;

/// <summary>Small helpers that turn raw Windows values into readable ones.</summary>
internal static class WindowsNames
{
    /// <summary>First build number of Windows 11.</summary>
    internal const int FirstWindows11Build = 22000;

    /// <summary>
    /// Windows 11 still stores "Windows 10 ..." as its product name in the registry.
    /// The build number tells the two apart.
    /// </summary>
    public static string ProductName(string? registryName, int? build)
    {
        var name = string.IsNullOrWhiteSpace(registryName) ? "Windows" : registryName.Trim();
        if (build >= FirstWindows11Build && name.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
        {
            return "Windows 11" + name["Windows 10".Length..];
        }

        return name;
    }

    public static string BuildText(string? build, int? revision) =>
        string.IsNullOrWhiteSpace(build) ? "?" : revision is { } r ? $"{build.Trim()}.{r}" : build.Trim();
}
