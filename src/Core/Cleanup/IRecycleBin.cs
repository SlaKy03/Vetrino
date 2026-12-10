namespace Vetrino.Core.Cleanup;

/// <summary>What the Recycle Bin holds, over every drive.</summary>
public sealed record RecycleBinContent(long Bytes, long Items);

/// <summary>The Recycle Bin of the current user, as Windows reports it. Tests use their own.</summary>
public interface IRecycleBin
{
    /// <summary>What it holds, or null when Windows cannot tell.</summary>
    RecycleBinContent? Query();

    /// <summary>Empties it on every drive, without asking and without a sound. Throws when Windows refuses.</summary>
    void Empty();
}

/// <summary>Used where there is no Windows Recycle Bin: it cannot be read or emptied.</summary>
public sealed class UnavailableRecycleBin : IRecycleBin
{
    public RecycleBinContent? Query() => null;

    public void Empty() => throw new PlatformNotSupportedException();
}
