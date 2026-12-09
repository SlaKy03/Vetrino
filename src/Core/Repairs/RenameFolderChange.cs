using System.Globalization;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Repairs;

/// <summary>
/// Renames one of the Windows Update folders (<c>SoftwareDistribution</c>, <c>catroot2</c>) to a
/// <c>.bak</c> name, so Windows creates a fresh one. Nothing is deleted and the old folder can be put back.
/// Any other folder is refused.
/// </summary>
public sealed class RenameFolderChange : IChange
{
    private readonly RepairEnvironment _environment;
    private readonly TimeProvider _time;

    internal RenameFolderChange(string path, RepairEnvironment environment, TimeProvider time)
    {
        Target = Path.GetFullPath(path);
        _environment = environment;
        _time = time;
    }

    public ChangeKind Kind => ChangeKind.RenameFolder;

    public string Target { get; }

    public ChangeCheck Check()
    {
        if (!_environment.IsWindows)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNotWindows));
        }

        if (!_environment.IsAdministrator)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNeedsAdmin));
        }

        var allowed = _environment.RenamableFolders
            .Any(f => string.Equals(Path.GetFullPath(f), Target, StringComparison.OrdinalIgnoreCase));
        if (!allowed)
        {
            return ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonFolderNotAllowed));
        }

        return Directory.Exists(Target) ? ChangeCheck.Ready : ChangeCheck.NotFound(Text.Get(TextKeys.SafetyReasonNotFound));
    }

    public string? Apply()
    {
        var destination = FreeName();
        Directory.Move(Target, destination);
        return Text.Format(TextKeys.SafetyDetailRenamed, destination);
    }

    // The first name that is not taken: X.bak, X.bak-20261209-203000, X.bak-20261209-203000-2...
    private string FreeName()
    {
        var plain = Target + ".bak";
        if (!Exists(plain))
        {
            return plain;
        }

        var stamped = $"{Target}.bak-{_time.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}";
        var candidate = stamped;
        for (var n = 2; Exists(candidate); n++)
        {
            candidate = $"{stamped}-{n}";
        }

        return candidate;
    }

    private static bool Exists(string path) => Directory.Exists(path) || File.Exists(path);
}
