namespace Vetrino.Core.Profiles;

/// <summary>
/// How the profiles are read. The default is what the Read button does: all four folders measured at once, as fast
/// as possible. A read that nobody is waiting for (the one made when the window opens) is <see cref="Gentle"/>.
/// </summary>
public sealed record ProfileReadOptions
{
    /// <summary>How many folders are measured at once by a normal read.</summary>
    public const int NormalParallelism = 4;

    /// <summary>How many folders are measured at once by a gentle read.</summary>
    public const int GentleParallelism = 2;

    /// <summary>The read of the Read button.</summary>
    public static ProfileReadOptions Default { get; } = new();

    /// <summary>
    /// Measures fewer folders at the same time, each in the background mode of Windows (low processor and disk
    /// priority). The result is the same; it only takes a little longer.
    /// </summary>
    public bool Gentle { get; init; }

    /// <summary>Stops the read early, for example when the window is closed.</summary>
    public CancellationToken Cancellation { get; init; }

    internal int Parallelism => Gentle ? GentleParallelism : NormalParallelism;
}
