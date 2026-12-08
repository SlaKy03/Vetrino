namespace Vetrino.Core.Overview.Windows;

/// <summary>Reads the enabled/disabled flag that Task Manager keeps for startup items.</summary>
internal static class StartupApproval
{
    /// <summary>An even first byte means enabled, an odd one disabled. No flag means enabled.</summary>
    public static bool IsEnabled(byte[]? approvedData) => approvedData is not { Length: > 0 } || (approvedData[0] & 1) == 0;
}
