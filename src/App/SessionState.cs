using Vetrino.Core.Events;
using Vetrino.Core.Overview;

namespace Vetrino.App;

/// <summary>Results gathered so far in this run, shared by the pages so the report can include all of them.</summary>
internal sealed class SessionState
{
    public PcOverview? Overview { get; set; }

    public EventDiagnosis? Events { get; set; }
}
