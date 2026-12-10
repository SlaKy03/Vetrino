namespace Vetrino.Core.Cleanup;

/// <summary>
/// What one area holds that can be removed. <see cref="Problem"/> says why it cannot be cleaned now, for example
/// missing administrator rights; the sizes are then zero or only what could be read.
/// </summary>
public sealed record CleanupAreaScan(CleanupArea Area, long Bytes, long Items, string? Problem = null)
{
    public CleanupAreaInfo Info => CleanupCatalog.Get(Area);

    /// <summary>True when there is something to remove and nothing stops it.</summary>
    public bool CanClean => Problem is null && Items > 0;
}

/// <summary>The result of measuring every area.</summary>
public sealed record CleanupScan(IReadOnlyList<CleanupAreaScan> Areas)
{
    /// <summary>Space that can be freed in the areas that can be cleaned now.</summary>
    public long FreeableBytes => Areas.Where(a => a.CanClean).Sum(a => a.Bytes);

    public CleanupAreaScan Get(CleanupArea area) => Areas.First(a => a.Area == area);
}
