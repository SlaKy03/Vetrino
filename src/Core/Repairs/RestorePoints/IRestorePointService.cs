using Vetrino.Core.Localization;

namespace Vetrino.Core.Repairs.RestorePoints;

/// <summary>What happened when a restore point was requested.</summary>
/// <param name="Created">True only when Windows really has a new restore point.</param>
/// <param name="SequenceNumber">Number Windows gave to the new point, when it was created.</param>
/// <param name="Problem">Why no point was created, already translated.</param>
public sealed record RestorePointResult(bool Created, long SequenceNumber, string? Problem)
{
    public static RestorePointResult Success(long sequenceNumber) => new(true, sequenceNumber, null);

    public static RestorePointResult Failure(string problem) => new(false, 0, problem);
}

/// <summary>Creates a System Restore point. Windows and the tests each have their own implementation.</summary>
public interface IRestorePointService
{
    /// <summary>Asks Windows for a restore point and reports whether one was really created.</summary>
    RestorePointResult Create(string description);
}

/// <summary>Used where restore points do not exist (not Windows): it never creates anything.</summary>
public sealed class UnavailableRestorePointService : IRestorePointService
{
    public RestorePointResult Create(string description) =>
        RestorePointResult.Failure(Text.Get(TextKeys.SafetyReasonNotWindows));
}
