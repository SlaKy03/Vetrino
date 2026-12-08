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
    public static IReadOnlyList<WmiRow> Query(string wql, string scope = @"root\cimv2")
    {
        var rows = new List<WmiRow>();
        using var searcher = new ManagementObjectSearcher(scope, wql);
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
