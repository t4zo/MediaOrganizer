using MediaOrganizer.Core.Metadata;

namespace MediaOrganizer.Core.Tests;

public sealed class ImageCacheTests : IDisposable
{
    /// <summary>Três imagens de 100 bytes, com o hash de cada uma.</summary>
    private const long RoomForThree = 3 * (100 + 16);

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
        var cache = New(RoomForThree);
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
        foreach (var key in new[] { "a", "b", "c" }) new ImageCache(_directory, RoomForThree, clock).Set(key, new byte[100]);

        var cache = new ImageCache(_directory, RoomForThree, clock);
        cache.Set("d", new byte[100]);

        Assert.Null(cache.Get("a"));
        Assert.Equal(3, Directory.GetFiles(_directory).Length);
    }

    [Fact]
    public void ReplacingAnImageDoesNotCountTwice()
    {
        var cache = New(RoomForThree);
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

    /// <summary>Pasta só de leitura, ou arquivos de outra conta: dá para ler a imagem, mas não mudar a data dela.</summary>
    [Fact]
    public void ImageIsUsedEvenIfItsDateCannotChange()
    {
        New().Set("a", [1, 2, 3]);

        Assert.Equal([1, 2, 3], new ImageCache(_directory, ImageCache.DefaultMaxBytes, new DeniedClock()).Get("a"));
        Assert.Equal([1, 2, 3], New().Get("a"));
    }

    [Fact]
    public void DamagedImageIsDiscarded()
    {
        var cache = New();
        cache.Set("a", [1, 2, 3, 4]);
        var file = Assert.Single(Directory.GetFiles(_directory));
        File.WriteAllBytes(file, File.ReadAllBytes(file)[..^1]);

        Assert.Null(cache.Get("a"));
        Assert.Empty(Directory.GetFiles(_directory));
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

    /// <summary>O relógio só é lido para mudar a data do arquivo: falhar aqui é como o sistema recusar a mudança.</summary>
    private sealed class DeniedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => throw new UnauthorizedAccessException();
    }

    /// <summary>Avança 1 s a cada leitura, para a ordem de uso não depender da velocidade do teste.</summary>
    private sealed class TickingClock : TimeProvider
    {
        private long _seconds;

        public override DateTimeOffset GetUtcNow() =>
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(Interlocked.Increment(ref _seconds));
    }
}
