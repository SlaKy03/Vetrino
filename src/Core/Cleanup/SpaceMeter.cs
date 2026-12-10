namespace Vetrino.Core.Cleanup;

/// <summary>Measures files and folders without following links and skipping what cannot be read.</summary>
internal static class SpaceMeter
{
    private static readonly EnumerationOptions Deep = new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    public static long SizeOf(FileSystemInfo entry)
    {
        if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return 0;
        }

        if (entry is FileInfo file)
        {
            return file.Length;
        }

        try
        {
            return ((DirectoryInfo)entry).EnumerateFiles("*", Deep).Sum(f => f.Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
