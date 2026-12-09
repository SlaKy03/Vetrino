using Vetrino.Core.Localization;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Repairs.RestorePoints;

/// <summary>
/// Asks Windows for a System Restore point. It changes no file of the PC: it only adds a point the
/// user can go back to. It needs administrator rights, and fails if Windows does not create the point.
/// </summary>
public sealed class RestorePointChange : IChange
{
    private readonly IRestorePointService _service;
    private readonly RepairEnvironment _environment;

    internal RestorePointChange(string description, IRestorePointService service, RepairEnvironment environment)
    {
        Target = description;
        _service = service;
        _environment = environment;
    }

    public ChangeKind Kind => ChangeKind.CreateRestorePoint;

    /// <summary>The name the point will have in System Restore.</summary>
    public string Target { get; }

    public ChangeCheck Check()
    {
        if (!_environment.IsWindows)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNotWindows));
        }

        return _environment.IsAdministrator
            ? ChangeCheck.Ready
            : ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNeedsAdmin));
    }

    public string? Apply()
    {
        var result = _service.Create(Target);
        return result.Created
            ? Text.Format(TextKeys.RestorePointCreated, result.SequenceNumber)
            : throw new InvalidOperationException(result.Problem ?? Text.Get(TextKeys.RestorePointNotCreated));
    }
}
