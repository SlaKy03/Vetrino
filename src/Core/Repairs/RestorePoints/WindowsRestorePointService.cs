using System.Globalization;
using System.Management;
using System.Runtime.Versioning;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Repairs.RestorePoints;

/// <summary>
/// Creates a restore point through the System Restore interface of Windows (WMI, <c>root\default</c>),
/// without starting any other program. Windows allows one automatic point every 24 hours and does not
/// say so in the return code, so the list of points is compared before and after the request.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsRestorePointService : IRestorePointService
{
    private const string ClassPath = @"\\.\root\default:SystemRestore";

    /// <summary>MODIFY_SETTINGS: the point is taken before a change of settings.</summary>
    private const uint ModifySettings = 12;

    /// <summary>BEGIN_SYSTEM_CHANGE: the point is created at once.</summary>
    private const uint BeginSystemChange = 100;

    /// <summary>ERROR_SERVICE_DISABLED: System Restore is turned off.</summary>
    private const uint ServiceDisabled = 1058;

    public RestorePointResult Create(string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        try
        {
            using var restore = new ManagementClass(ClassPath);
            var before = LastSequenceNumber(restore);

            using var input = restore.GetMethodParameters("CreateRestorePoint");
            input["Description"] = description;
            input["RestorePointType"] = ModifySettings;
            input["EventType"] = BeginSystemChange;

            using var output = restore.InvokeMethod("CreateRestorePoint", input, null);
            if (output?["ReturnValue"] is not { } raw)
            {
                return RestorePointResult.Failure(Text.Get(TextKeys.RestorePointNotCreated));
            }

            var code = Convert.ToUInt32(raw, CultureInfo.InvariantCulture);
            if (code == ServiceDisabled)
            {
                return RestorePointResult.Failure(Text.Get(TextKeys.RestorePointTurnedOff));
            }

            if (code != 0)
            {
                return RestorePointResult.Failure(Text.Format(TextKeys.RestorePointRefused, code));
            }

            var after = LastSequenceNumber(restore);
            return after > before
                ? RestorePointResult.Success(after)
                : RestorePointResult.Failure(Text.Get(TextKeys.RestorePointNotCreated));
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            return RestorePointResult.Failure(Text.Format(TextKeys.RestorePointUnavailable, ex.Message));
        }
    }

    private static long LastSequenceNumber(ManagementClass restore)
    {
        long last = 0;
        using var points = restore.GetInstances();
        foreach (ManagementBaseObject point in points)
        {
            using (point)
            {
                if (point["SequenceNumber"] is { } number)
                {
                    last = Math.Max(last, Convert.ToInt64(number, CultureInfo.InvariantCulture));
                }
            }
        }

        return last;
    }
}
