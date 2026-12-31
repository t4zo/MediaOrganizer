using MediaOrganizer.Core.Metadata;

namespace MediaOrganizer.Core.Tests;

public sealed class ImageCacheTests : IDisposable
{
    private readonly TempLibrary _library = new();
    private readonly string _directory;

    public ImageCacheTests() => _directory = Path.Combine(_library.Data.CacheDirectory, "images");

    public void Dispose() => _library.Dispose();

    [Fact]
    public void KeepsImagesBetweenRuns()
    {
        New().Set("w342/a.jpg", [1, 2, 3]);

        Assert.Equal([1, 2, 3], New().Get("w342/a.jpg"));
        Assert.Null(New().Get("w154/a.jpg"));
    }

    [Fact]
    public void RemovesTheLeastRecentlyUsedWhenFull()
    {
        var cache = New(300);
        foreach (var key in new[] { "a", "b", "c" }) cache.Set(key, new byte[100]);
        Assert.NotNull(cache.Get("a"));

        cache.Set("d", new byte[100]);

        Assert.Null(cache.Get("b"));
        Assert.All(["a", "c", "d"], key => Assert.NotNull(cache.Get(key)));
    }

    [Fact]
    public void CountsWhatWasAlreadyOnDisk()
    {
        var clock = new TickingClock();
        foreach (var key in new[] { "a", "b", "c" }) new ImageCache(_directory, 300, clock).Set(key, new byte[100]);

        var cache = new ImageCache(_directory, 300, clock);
        cache.Set("d", new byte[100]);

        Assert.Null(cache.Get("a"));
        Assert.Equal(3, Directory.GetFiles(_directory).Length);
    }

    [Fact]
    public void ReplacingAnImageDoesNotCountTwice()
    {
        var cache = New(300);
        cache.Set("a", new byte[100]);
        for (var i = 0; i < 5; i++) cache.Set("b", new byte[100]);

        Assert.NotNull(cache.Get("a"));
    }

    [Fact]
    public void SurvivesItsFolderBeingDeleted()
    {
        var cache = New();
        cache.Set("a", [1]);
        Directory.Delete(_library.Data.CacheDirectory, recursive: true);

        Assert.Null(cache.Get("a"));
        cache.Set("a", [2]);
        Assert.Equal([2], cache.Get("a"));
    }

    [Fact]
    public void RemovedImageIsGone()
    {
        var cache = New();
        cache.Set("a", [1]);

        cache.Remove("a");
        cache.Remove("nunca existiu");

        Assert.Null(cache.Get("a"));
    }

    [Fact]
    public void TwoInstancesCanShareTheFolder()
    {
        ImageCache[] caches = [New(1000), New(1000)];

        Parallel.For(0, 400, i =>
        {
            var cache = caches[i % 2];
            cache.Set($"{i % 20}", new byte[100]);
            Assert.True(cache.Get($"{(i + 7) % 20}") is null or { Length: 100 });
        });
    }

    private ImageCache New(long maxBytes = ImageCache.DefaultMaxBytes) => new(_directory, maxBytes, new TickingClock());

    /// <summary>Avança 1 s a cada leitura, para a ordem de uso não depender da velocidade do teste.</summary>
    private sealed class TickingClock : TimeProvider
    {
        private long _seconds;

        public override DateTimeOffset GetUtcNow() =>
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(Interlocked.Increment(ref _seconds));
    }
}
