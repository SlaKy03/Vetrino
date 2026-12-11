using Vetrino.Core.Profiles;

namespace Vetrino.Core.Tests.Profiles;

public sealed class FolderSizeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "VetrinoFolderSize", Guid.NewGuid().ToString("N"));

    public FolderSizeTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void Measure_AddsUpFilesInAllSubfolders()
    {
        Directory.CreateDirectory(Path.Combine(_root, "a", "b"));
        File.WriteAllBytes(Path.Combine(_root, "one.bin"), new byte[100]);
        File.WriteAllBytes(Path.Combine(_root, "a", "two.bin"), new byte[250]);
        File.WriteAllBytes(Path.Combine(_root, "a", "b", "three.bin"), new byte[1000]);

        var result = FolderSize.Measure(_root, TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);

        Assert.Equal(1350, result.Bytes);
        Assert.True(result.Complete);
    }

    [Fact]
    public void Measure_OfAnEmptyFolderIsZero()
    {
        var result = FolderSize.Measure(_root, TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);

        Assert.Equal(0, result.Bytes);
        Assert.True(result.Complete);
    }

    [Fact]
    public void Measure_OfAMissingFolderIsNotComplete()
    {
        var result = FolderSize.Measure(Path.Combine(_root, "missing"), TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);

        Assert.False(result.Complete);
    }

    [Fact]
    public void Measure_StopsWhenTheTimeIsUp()
    {
        File.WriteAllBytes(Path.Combine(_root, "one.bin"), new byte[10]);

        var result = FolderSize.Measure(_root, TimeSpan.FromTicks(-1), TestContext.Current.CancellationToken);

        Assert.False(result.Complete);
    }

    [Fact]
    public void Measure_StopsWithACancelledToken()
    {
        File.WriteAllBytes(Path.Combine(_root, "one.bin"), new byte[10]);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.Throws<OperationCanceledException>(() => FolderSize.Measure(_root, TimeSpan.FromMinutes(1), cancelled.Token));
    }

    [Fact]
    public void Measure_WithATokenThatIsNotCancelled_GivesTheSameSize()
    {
        File.WriteAllBytes(Path.Combine(_root, "one.bin"), new byte[100]);
        using var source = new CancellationTokenSource();

        var result = FolderSize.Measure(_root, TimeSpan.FromMinutes(1), source.Token);

        Assert.Equal(100, result.Bytes);
        Assert.True(result.Complete);
    }
}
