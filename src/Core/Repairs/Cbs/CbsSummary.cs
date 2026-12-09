namespace Vetrino.Core.Repairs.Cbs;

/// <summary>What the System File Checker wrote in <c>CBS.log</c> during one run.</summary>
/// <param name="Repaired">Files that were corrupted and were replaced from the component store.</param>
/// <param name="NotRepaired">Files that are corrupted and could not be repaired.</param>
public sealed record CbsSummary(IReadOnlyList<string> Repaired, IReadOnlyList<string> NotRepaired)
{
    public bool IsEmpty => Repaired.Count == 0 && NotRepaired.Count == 0;
}
