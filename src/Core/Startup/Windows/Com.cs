using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Versioning;

namespace Vetrino.Core.Startup.Windows;

/// <summary>
/// Late-bound calls to a COM automation object (IDispatch), such as the Task Scheduler. Errors are
/// thrown as the COM exception itself, not wrapped in a reflection exception.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class Com
{
    public static object Create(string progId)
    {
        var type = Type.GetTypeFromProgID(progId, throwOnError: true)!;
        return Activator.CreateInstance(type) ?? throw new InvalidOperationException(progId);
    }

    public static object? Get(object target, string name, params object?[] args) =>
        Invoke(target, name, BindingFlags.GetProperty, args);

    public static void Set(object target, string name, object? value) =>
        Invoke(target, name, BindingFlags.SetProperty, [value]);

    public static object? Call(object target, string name, params object?[] args) =>
        Invoke(target, name, BindingFlags.InvokeMethod, args);

    /// <summary>A property or method result that must be an object: null is reported as an error, not passed on.</summary>
    public static object Required(object? value, string name) =>
        value ?? throw new InvalidOperationException(name);

    public static string Text(object target, string name) =>
        Convert.ToString(Get(target, name), CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>The items of an automation collection, which counts from 1.</summary>
    public static IEnumerable<object> Items(object collection)
    {
        var count = Count(collection);
        for (var i = 1; i <= count; i++)
        {
            if (Item(collection, i) is { } item)
            {
                yield return item;
            }
        }
    }

    public static int Count(object collection) => Convert.ToInt32(Get(collection, "Count"), CultureInfo.InvariantCulture);

    /// <summary>One item of an automation collection; the first is 1.</summary>
    public static object? Item(object collection, int index) => Get(collection, "Item", index);

    private static object? Invoke(object target, string name, BindingFlags flags, object?[] args)
    {
        try
        {
            return target.GetType().InvokeMember(name, flags, null, target, args, CultureInfo.InvariantCulture);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }
}
