using System.Globalization;
using Vetrino.Core.Events;
using Vetrino.Core.Localization;
using Vetrino.Core.Repairs;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Overview.Report;

/// <summary>
/// Decides what the report shows and in which shape. The sections come from the same builders as the window and the
/// console, so what counts as a warning is decided in one place; lists that are better as a table (disks, startup
/// items, repeated errors, what was done) are drawn from the facts behind those sections.
/// </summary>
internal sealed class ReportComposer(CultureInfo culture)
{
    public ReportDocument Compose(PcOverview overview, EventDiagnosis? events, IReadOnlyList<RunReport>? actions)
    {
        var views = new List<ViewSection>();
        var parts = new List<ReportPart>();

        foreach (var section in new OverviewViewBuilder(culture).Build(overview))
        {
            views.Add(section);
            parts.Add(OverviewPart(overview, section));
        }

        if (events is not null)
        {
            var sections = new EventsViewBuilder(culture).Build(events);
            for (var i = 0; i < sections.Count; i++)
            {
                views.Add(sections[i]);

                // The second section is the list of repeated errors, present only when there are some.
                parts.Add(i == 1 && events.Recurring.Count > 0 ? RecurringPart(events, sections[i]) : Generic(sections[i]));
            }
        }

        if (actions is { Count: > 0 })
        {
            var sections = new RepairsViewBuilder(culture).Build(actions);
            for (var i = 0; i < sections.Count; i++)
            {
                views.Add(sections[i]);
                parts.Add(ActionsPart(actions[i], sections[i]));
            }
        }

        var computerName = overview.Computer?.Name ?? Environment.MachineName;
        var warnings = views
            .SelectMany(s => s.Rows.Where(r => r.Level == RowLevel.Warning).Select(r => new ReportWarning(s.Title, r.Label, r.Value)))
            .ToList();

        return new ReportDocument(
            string.Format(culture, T(TextKeys.ReportTitle), computerName),
            T(TextKeys.ReportHeading),
            computerName,
            Subtitle(overview.Computer),
            string.Format(culture, T(TextKeys.ReportGenerated), AppInfo.Version, overview.CollectedAt.ToString("f", culture)),
            warnings,
            new DashboardBuilder(culture).Build(overview),
            Arrange(parts));
    }

    // Short lists go two by two, so the page stays compact and every row of the grid is full; a short list that has
    // no short neighbour, and everything with a table or long text, takes the whole width.
    private static List<ReportPart> Arrange(List<ReportPart> parts)
    {
        var result = new List<ReportPart>(parts.Count);
        for (var i = 0; i < parts.Count; i++)
        {
            if (IsCompact(parts[i]) && i + 1 < parts.Count && IsCompact(parts[i + 1]))
            {
                result.Add(parts[i] with { Wide = false });
                result.Add(parts[i + 1] with { Wide = false });
                i++;
            }
            else
            {
                result.Add(parts[i] with { Wide = true });
            }
        }

        return result;
    }

    private const int CompactRows = 10;
    private const int CompactValueLength = 70;

    private static bool IsCompact(ReportPart part) =>
        part.Blocks is [RowsBlock { Rows: var rows }]
        && rows.Count <= CompactRows
        && rows.All(r => !r.IsDetail && r.Value.Length <= CompactValueLength);

    private static string? Subtitle(ComputerInfo? computer)
    {
        if (computer is null)
        {
            return null;
        }

        var machine = string.Join(' ', new[] { computer.Manufacturer, computer.Model }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()));
        var line = string.Join(" · ", new[] { machine, computer.Domain?.Trim() ?? string.Empty }.Where(s => s.Length > 0));
        return line.Length == 0 ? null : line;
    }

    private string T(string key) => Text.Get(key, culture);

    private static ReportPart Generic(ViewSection section) =>
        new(section.Title, Attention(section), [new RowsBlock(section.Rows)]);

    private static int Attention(ViewSection section) => section.Rows.Count(r => r.Level == RowLevel.Warning);

    // A section is matched by its title, translated the same way the builder did it. A section that could not be
    // read has the same title and no facts behind it, so it falls back to the plain rows with the reason.
    private ReportPart OverviewPart(PcOverview overview, ViewSection section)
    {
        if (section.Groups.Count + section.FoldedGroups.Count > 0)
        {
            return new ReportPart(section.Title, Attention(section), [new GroupsBlock(section.Groups, section.FoldedGroups, section.FoldedTitle)]);
        }

        if (section.Title == T(TextKeys.OverviewDisks) && overview.Disks is { } disks && DiskTables(disks) is { Count: > 0 } tables)
        {
            return new ReportPart(section.Title, Attention(section), tables);
        }

        if (section.Title == T(TextKeys.OverviewStartup) && overview.Startup is { Count: > 0 } startup)
        {
            return new ReportPart(section.Title, Attention(section), [StartupTable(startup)]);
        }

        return Generic(section);
    }

    private List<ReportBlock> DiskTables(DiskInfo disks)
    {
        var blocks = new List<ReportBlock>();
        if (disks.Physical.Count > 0)
        {
            blocks.Add(new TableBlock(
                T(TextKeys.ReportDisksPhysical),
                [
                    new(T(TextKeys.ReportColDisk), true),
                    new(T(TextKeys.ReportColModel)),
                    new(T(TextKeys.ReportColSize), true),
                    new(T(TextKeys.ReportColType)),
                    new(T(TextKeys.ReportColInterface)),
                    new(T(TextKeys.ReportColHealth)),
                ],
                [.. disks.Physical.Select(PhysicalRow)]));
        }

        if (disks.Volumes.Count > 0)
        {
            blocks.Add(new TableBlock(
                T(TextKeys.ReportDisksVolumes),
                [
                    new(T(TextKeys.ReportColDrive)),
                    new(T(TextKeys.ReportColLabel)),
                    new(T(TextKeys.ReportColFileSystem)),
                    new(T(TextKeys.ReportColSize), true),
                    new(T(TextKeys.ReportColFree), true),
                    new(T(TextKeys.ReportColUsed), true),
                ],
                [.. disks.Volumes.Select(VolumeRow)]));
        }

        return blocks;
    }

    private IReadOnlyList<ReportCell> PhysicalRow(PhysicalDisk disk)
    {
        var (key, level) = disk.Health switch
        {
            DiskHealth.Healthy => (TextKeys.OverviewHealthHealthy, RowLevel.Good),
            DiskHealth.Warning => (TextKeys.OverviewHealthWarning, RowLevel.Warning),
            DiskHealth.Unhealthy => (TextKeys.OverviewHealthUnhealthy, RowLevel.Warning),
            _ => (TextKeys.OverviewHealthUnknown, RowLevel.Normal),
        };

        return
        [
            new(disk.Number.ToString(culture), Kind: ReportCellKind.Number),
            new(disk.Model.Trim()),
            new(ByteSize.Format(disk.SizeBytes, culture), Kind: ReportCellKind.Number),
            new(disk.MediaType?.Trim() ?? string.Empty),
            new(disk.BusType?.Trim() ?? string.Empty),
            new(T(key), level),
        ];
    }

    private IReadOnlyList<ReportCell> VolumeRow(Volume volume)
    {
        var known = volume.TotalBytes > 0;
        var usedShare = known ? Math.Clamp(1.0 - (double)volume.FreeBytes / volume.TotalBytes, 0, 1) : 0;
        var low = known && (double)volume.FreeBytes / volume.TotalBytes < OverviewViewBuilder.LowFreeSpaceShare;
        var level = low ? RowLevel.Warning : RowLevel.Normal;

        return
        [
            new(volume.Root, Kind: ReportCellKind.Code),
            new(volume.Label?.Trim() ?? string.Empty),
            new(volume.FileSystem),
            new(ByteSize.Format(volume.TotalBytes, culture), Kind: ReportCellKind.Number),
            new(ByteSize.Format(volume.FreeBytes, culture), level, ReportCellKind.Number),
            known
                ? new ReportCell((usedShare).ToString("P0", culture), level, ReportCellKind.Usage, usedShare)
                : new ReportCell(string.Empty, Kind: ReportCellKind.Number),
        ];
    }

    private TableBlock StartupTable(IReadOnlyList<StartupItem> items) => new(
        null,
        [
            new(T(TextKeys.ReportColName)),
            new(T(TextKeys.ReportColState)),
            new(T(TextKeys.ReportColLocation)),
            new(T(TextKeys.ReportColCommand)),
        ],
        [
            .. items.Select(item => (IReadOnlyList<ReportCell>)
            [
                new(item.Name),
                new(T(item.IsEnabled ? TextKeys.ReportStateEnabled : TextKeys.ReportStateDisabled)),
                new(item.Location, Kind: ReportCellKind.Code),
                new(item.Command, Kind: ReportCellKind.Code),
            ]),
        ]);

    private ReportPart RecurringPart(EventDiagnosis events, ViewSection section) => new(
        section.Title,
        Attention(section),
        [
            new TableBlock(
                null,
                [
                    new(T(TextKeys.ReportColSource)),
                    new(T(TextKeys.ReportColEventId), true),
                    new(T(TextKeys.ReportColCount), true),
                    new(T(TextKeys.ReportColLast)),
                    new(T(TextKeys.ReportColExample)),
                ],
                [
                    .. events.Recurring.Select(r => (IReadOnlyList<ReportCell>)
                    [
                        new(r.Provider),
                        new(r.Id.ToString(culture), Kind: ReportCellKind.Number),
                        new(r.Count.ToString("N0", culture), Kind: ReportCellKind.Number),
                        new(r.Last.ToString("g", culture)),
                        new(r.Sample ?? string.Empty),
                    ]),
                ]),
        ]);

    private ReportPart ActionsPart(RunReport run, ViewSection section)
    {
        if (run.Results.Count == 0)
        {
            return Generic(section);
        }

        return new ReportPart(
            section.Title,
            Attention(section),
            [
                new TableBlock(
                    null,
                    [
                        new(T(TextKeys.ReportColAction)),
                        new(T(TextKeys.ReportColTarget)),
                        new(T(TextKeys.ReportColResult)),
                        new(T(TextKeys.ReportColDetails)),
                    ],
                    [
                        .. run.Results.Select(result => (IReadOnlyList<ReportCell>)
                        [
                            new(SafetyText.Describe(result.Kind)),
                            new(result.Target, Kind: ReportCellKind.Code),
                            new(SafetyText.Describe(result.Outcome), OutcomeLevel(result.Outcome)),
                            new(result.Detail?.Trim() ?? string.Empty),
                        ]),
                    ]),
            ]);
    }

    // The same reading as the repairs section: done is good, failed or refused needs attention.
    private static RowLevel OutcomeLevel(ChangeOutcome outcome) => outcome switch
    {
        ChangeOutcome.Applied => RowLevel.Good,
        ChangeOutcome.Failed or ChangeOutcome.Blocked => RowLevel.Warning,
        _ => RowLevel.Normal,
    };
}
