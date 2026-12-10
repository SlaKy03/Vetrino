using System.Globalization;
using System.Management;
using System.Runtime.Versioning;

namespace Vetrino.Core.Overview.Windows;

/// <summary>One WMI object, read into plain values so nothing has to be disposed later.</summary>
[SupportedOSPlatform("windows")]
internal sealed class WmiRow(IReadOnlyDictionary<string, object?> values)
{
    public object? Get(string name) => values.GetValueOrDefault(name);

    public string? GetString(string name)
    {
        var text = Convert.ToString(Get(name), CultureInfo.InvariantCulture)?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    public long? GetLong(string name)
    {
        try
        {
            return Get(name) is { } value ? Convert.ToInt64(value, CultureInfo.InvariantCulture) : null;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            return null;
        }
    }

    public int? GetInt(string name) => GetLong(name) is { } value and >= int.MinValue and <= int.MaxValue ? (int)value : null;
}

/// <summary>Read-only WMI queries.</summary>
[SupportedOSPlatform("windows")]
internal static class Wmi
{
    /// <summary>
    /// How long one result may take. A WMI provider that hangs (a broken disk driver, a security
    /// product) would otherwise keep the overview loading for ever; it now fails like an unavailable class.
    /// </summary>
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public static IReadOnlyList<WmiRow> Query(string wql, string scope = @"root\cimv2")
    {
        var rows = new List<WmiRow>();
        var options = new System.Management.EnumerationOptions { Timeout = Timeout, Rewindable = false, ReturnImmediately = true };
        using var searcher = new ManagementObjectSearcher(new ManagementScope(scope), new ObjectQuery(wql), options);
        using var results = searcher.Get();
        foreach (ManagementBaseObject item in results)
        {
            using (item)
            {
                var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (PropertyData property in item.Properties)
                {
                    values[property.Name] = property.Value;
                }

                rows.Add(new WmiRow(values));
            }
        }

        return rows;
    }

    /// <summary>Like <see cref="Query"/>, but an unavailable class or scope gives an empty list.</summary>
    public static IReadOnlyList<WmiRow> TryQuery(string wql, string scope = @"root\cimv2")
    {
        try
        {
            return Query(wql, scope);
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            return [];
        }
    }
}
