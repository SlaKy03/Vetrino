namespace Vetrino.Core.Safety;

/// <summary>The kind of change an <see cref="IChange"/> makes. Shown to the user and written to the log.</summary>
public enum ChangeKind
{
    DeleteFile,
    DeleteFolder,
    DeleteRegistryKey,
}
