using Vetrino.Core.Events;
using Vetrino.Core.Overview;
using Vetrino.Core.Safety;

namespace Vetrino.App;

/// <summary>Results gathered so far in this run, shared by the pages so the report can include all of them.</summary>
internal sealed class SessionState
{
    /// <summary>True while the title bar switch is on: every change is only simulated, nothing is touched.</summary>
    public bool Simulation { get; set; }

    public PcOverview? Overview { get; set; }

    public EventDiagnosis? Events { get; set; }

    /// <summary>Repairs run in this session, simulated or real, in the order they were run.</summary>
    public List<RunReport> Runs { get; } = [];
}
