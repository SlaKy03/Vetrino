using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Cleanup;

/// <summary>
/// Empties the Recycle Bin of the current user on every drive, through Windows. There is no backup: the Recycle
/// Bin is already the second chance, and a copy of it would keep the space it is meant to free.
/// </summary>
public sealed class EmptyRecycleBinChange : IIrreversibleChange
{
    private readonly IRecycleBin _bin;
    private readonly RepairEnvironment _environment;

    internal EmptyRecycleBinChange(IRecycleBin bin, RepairEnvironment environment)
    {
        _bin = bin;
        _environment = environment;
    }

    public ChangeKind Kind => ChangeKind.EmptyRecycleBin;

    public string Target => Text.Get(TextKeys.CleanupBinTitle);

    public string Warning => Text.Get(TextKeys.CleanupBinWarning);

    public ChangeCheck Check()
    {
        if (!_environment.IsWindows)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNotWindows));
        }

        return _bin.Query() switch
        {
            null => ChangeCheck.Blocked(Text.Get(TextKeys.CleanupBinUnreadable)),
            { Items: 0 } => ChangeCheck.NotFound(Text.Get(TextKeys.CleanupBinAlreadyEmpty)),
            _ => ChangeCheck.Ready,
        };
    }

    public string? Apply()
    {
        var before = _bin.Query();
        _bin.Empty();
        return before is null
            ? null
            : Text.Format(TextKeys.CleanupDetailBinEmptied, before.Items, ByteSize.Format(before.Bytes, System.Globalization.CultureInfo.CurrentCulture));
    }
}
