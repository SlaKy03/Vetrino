using Vetrino.Core.Localization;

namespace Vetrino.Core.Programs;

/// <summary>What the user should know about a program before removing it, for the window and the console.</summary>
public static class ProgramNotes
{
    public static IReadOnlyList<string> For(InstalledProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);

        if (program.IsProtected)
        {
            return [Text.Get(TextKeys.ProgramsProtectedShort)];
        }

        if (program.NoRemove)
        {
            return [Text.Get(TextKeys.ProgramsReasonNoRemove)];
        }

        if (program.Uninstaller is null)
        {
            return [Text.Get(TextKeys.ProgramsNoUninstallerShort)];
        }

        return ProgramRules.IsSharedRuntime(program) ? [Text.Get(TextKeys.ProgramsSharedRuntimeHint)] : [];
    }

    /// <summary>Size as people read it: <c>850 KB</c>, <c>120 MB</c>, <c>1.4 GB</c>.</summary>
    public static string Size(long? kilobytes, IFormatProvider? culture = null)
    {
        if (kilobytes is not { } kb || kb <= 0)
        {
            return string.Empty;
        }

        return kb switch
        {
            < 1024 => string.Format(culture, "{0} KB", kb),
            < 1024 * 1024 => string.Format(culture, "{0:0} MB", kb / 1024d),
            _ => string.Format(culture, "{0:0.0} GB", kb / (1024d * 1024d)),
        };
    }
}
