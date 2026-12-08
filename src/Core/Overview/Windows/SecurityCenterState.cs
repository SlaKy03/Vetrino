namespace Vetrino.Core.Overview.Windows;

/// <summary>
/// Decodes the <c>productState</c> number that Windows Security Center keeps for
/// each antivirus: bits 12-15 tell if it is on, bits 4-7 if its signatures are old.
/// </summary>
internal readonly record struct SecurityCenterState(bool IsEnabled, bool IsUpToDate)
{
    public static SecurityCenterState Decode(long productState) => new(
        IsEnabled: ((productState >> 12) & 0xF) == 1,
        IsUpToDate: ((productState >> 4) & 0xF) == 0);
}
