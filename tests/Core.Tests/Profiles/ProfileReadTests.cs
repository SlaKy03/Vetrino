using Vetrino.Core.Profiles;
using Vetrino.Core.Repairs;

namespace Vetrino.Core.Tests.Profiles;

/// <summary>How the planner passes the way of reading (gentle, cancellable) on to the source.</summary>
public class ProfileReadTests
{
    private static readonly RepairEnvironment Environment = new() { IsWindows = true, IsAdministrator = true };

    // A source that records which of its two ways of reading was used.
    private sealed class RecordingSource : IProfileSource
    {
        public int PlainReads { get; private set; }

        public ProfileReadOptions? LastOptions { get; private set; }

        public ProfileList ReadAll()
        {
            PlainReads++;
            return new([FakeProfiles.Profile()], []);
        }

        public ProfileList ReadAll(ProfileReadOptions options)
        {
            LastOptions = options;
            options.Cancellation.ThrowIfCancellationRequested();
            return new([FakeProfiles.Profile()], []);
        }
    }

    // A source that only knows the plain read, like the sources made before the options existed.
    private sealed class PlainSource : IProfileSource
    {
        public int Reads { get; private set; }

        public ProfileList ReadAll()
        {
            Reads++;
            return new([FakeProfiles.Profile()], []);
        }
    }

    private static ProfilePlanner Planner(IProfileSource source) => new(source, new FakeProfiles(), Environment);

    [Fact]
    public void Read_WithoutOptions_IsThePlainRead()
    {
        var source = new RecordingSource();

        var list = Planner(source).Read();

        Assert.Single(list.Profiles);
        Assert.Equal(1, source.PlainReads);
        Assert.Null(source.LastOptions);
    }

    [Fact]
    public void Read_WithOptions_PassesThemOnToTheSource()
    {
        var source = new RecordingSource();
        using var cancel = new CancellationTokenSource();
        var options = new ProfileReadOptions { Gentle = true, Cancellation = cancel.Token };

        Planner(source).Read(options);

        Assert.Same(options, source.LastOptions);
        Assert.Equal(0, source.PlainReads);
    }

    [Fact]
    public void Read_ACancelledRead_ThrowsInsteadOfReturningAList()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        Assert.Throws<OperationCanceledException>(() => Planner(new RecordingSource()).Read(new ProfileReadOptions { Cancellation = cancel.Token }));
    }

    [Fact]
    public void Read_ASourceThatIgnoresTheOptions_StillReadsTheProfiles()
    {
        var source = new PlainSource();

        var list = Planner(source).Read(new ProfileReadOptions { Gentle = true });

        Assert.Single(list.Profiles);
        Assert.Equal(1, source.Reads);
    }

    [Fact]
    public void Options_AGentleReadMeasuresFewerFoldersAtOnce()
    {
        Assert.Equal(ProfileReadOptions.NormalParallelism, ProfileReadOptions.Default.Parallelism);
        Assert.Equal(ProfileReadOptions.GentleParallelism, new ProfileReadOptions { Gentle = true }.Parallelism);
        Assert.True(ProfileReadOptions.GentleParallelism < ProfileReadOptions.NormalParallelism);
        Assert.False(ProfileReadOptions.Default.Gentle);
    }
}
