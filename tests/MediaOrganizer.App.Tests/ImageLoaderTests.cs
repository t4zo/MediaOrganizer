using Avalonia.Media;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.State;
using SkiaSharp;
using static MediaOrganizer.Core.Metadata.TmdbImageSize;

namespace MediaOrganizer.App.Tests;

public sealed class ImageLoaderTests : IDisposable
{
    private static readonly byte[] Image = AppHarness.SolidImage(20, 30, Colors.Red);

    private readonly TempLibrary _library = new();
    private readonly FakeTmdb _tmdb = new();
    private readonly FakeNet _net;
    private readonly HttpClient _http;

    public ImageLoaderTests()
    {
        _net = new FakeNet(_tmdb);
        _http = new HttpClient(_net);
    }

    public void Dispose()
    {
        _http.Dispose();
        _net.Dispose();
        _tmdb.Dispose();
        _library.Dispose();
    }

    [Fact]
    public Task DownloadsOnce() => Ui.Run(async () =>
    {
        _net.Images["w342/a.jpg"] = Image;
        var loader = New();

        var both = await Task.WhenAll(loader.LoadAsync("/a.jpg", W342), loader.LoadAsync("/a.jpg", W342));

        Assert.NotNull(both[0]);
        Assert.Same(both[0], both[1]);
        Assert.Same(both[0], await loader.LoadAsync("/a.jpg", W342));
        Assert.Same(both[0], loader.Peek("/a.jpg", W342));
        Assert.Equal(["w342/a.jpg"], _net.ImageRequests);
    });

    [Fact]
    public Task EachSizeIsAnotherImage() => Ui.Run(async () =>
    {
        _net.Images["w342/a.jpg"] = Image;
        _net.Images["w154/a.jpg"] = AppHarness.SolidImage(10, 15, Colors.Red);
        var loader = New();

        Assert.Equal(20, (await loader.LoadAsync("/a.jpg", W342))!.PixelSize.Width);
        Assert.Null(loader.Peek("/a.jpg", W154));
        Assert.Equal(10, (await loader.LoadAsync("/a.jpg", W154))!.PixelSize.Width);
    });

    [Fact]
    public Task WorksOfflineFromDisk() => Ui.Run(async () =>
    {
        _net.Images["w342/a.jpg"] = Image;
        await New().LoadAsync("/a.jpg", W342);
        _net.Images.Clear();

        Assert.NotNull(await New().LoadAsync("/a.jpg", W342));
        Assert.Single(_net.ImageRequests);
    });

    [Fact]
    public Task FailureIsTriedAgainAfterAPause() => Ui.Run(async () =>
    {
        var clock = new ManualClock();
        var loader = new ImageLoader(_http, Disk(), time: clock);
        for (var i = 0; i < 3; i++) Assert.Null(await loader.LoadAsync("/falha.jpg", W342));
        Assert.Single(_net.ImageRequests);

        _net.Images["w342/falha.jpg"] = _net.Images["w342/outra.jpg"] = Image;
        Assert.NotNull(await loader.LoadAsync("/outra.jpg", W342)); // só a que falhou espera
        clock.Now += ImageLoader.PauseAfterFailure;

        Assert.NotNull(await loader.LoadAsync("/falha.jpg", W342));
    });

    [Fact]
    public Task CollectionAsksOnceForEachCoverThatFails() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(12, 4, arrange: a => a.Net.Images.Clear());

        Assert.NotEmpty(app.Net.ImageRequests);
        Assert.Equal(app.Net.ImageRequests.Distinct(), app.Net.ImageRequests);
    });

    /// <summary>Queda de energia: o arquivo fica cortado, ou com o tamanho certo e zeros no fim. O Skia abre muitos deles sem reclamar.</summary>
    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg, 0.05, false)]
    [InlineData(SKEncodedImageFormat.Jpeg, 0.5, false)]
    [InlineData(SKEncodedImageFormat.Jpeg, 0.9, false)]
    [InlineData(SKEncodedImageFormat.Jpeg, 0.5, true)]
    [InlineData(SKEncodedImageFormat.Png, 0.5, false)]
    public Task DamagedFileIsDownloadedAgain(SKEncodedImageFormat format, double kept, bool zeros) => Ui.Run(async () =>
    {
        var image = Photo(format);
        _net.Images["w342/a.jpg"] = image;
        await New().LoadAsync("/a.jpg", W342);
        var file = Assert.Single(Directory.GetFiles(Path.Combine(_library.Data.CacheDirectory, "images")));
        var content = await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken);
        var cut = (int)(content.Length * kept);
        if (zeros) Array.Clear(content, cut, content.Length - cut);
        else Array.Resize(ref content, cut);
        await File.WriteAllBytesAsync(file, content, TestContext.Current.CancellationToken);

        Assert.NotNull(await New().LoadAsync("/a.jpg", W342));

        Assert.Equal(2, _net.ImageRequests.Count);
        Assert.Equal(image, Disk().Get("w342/a.jpg"));
    });

    [Fact]
    public Task ContentThatIsNotAnImageIsNotKept() => Ui.Run(async () =>
    {
        _net.Images["w342/a.jpg"] = "<html>login do wi-fi</html>"u8.ToArray();

        Assert.Null(await New().LoadAsync("/a.jpg", W342));

        Assert.Null(Disk().Get("w342/a.jpg"));
    });

    [Fact]
    public Task MemoryHasALimit() => Ui.Run(async () =>
    {
        for (var i = 1; i <= 4; i++) _net.Images[$"w342/{i}.jpg"] = Image;
        var small = new ImageLoader(_http, Disk(), memoryLimit: 3 * 20 * 30 * 4);

        for (var i = 1; i <= 4; i++) await small.LoadAsync($"/{i}.jpg", W342);

        Assert.Null(small.Peek("/1.jpg", W342));
        Assert.All([2, 3, 4], i => Assert.NotNull(small.Peek($"/{i}.jpg", W342)));
    });

    [Fact]
    public Task WithoutPathThereIsNoImage() => Ui.Run(async () =>
    {
        Assert.Null(await New().LoadAsync(null, W342));
        Assert.Null(New().Peek(null, W342));
        Assert.Empty(_net.ImageRequests);
    });

    [Fact]
    public Task ClearingTheCacheWhileImagesAreInUseDoesNotFail() => Ui.Run(async () =>
    {
        using var app = new AppHarness();
        app.Net.Images["w342/a.jpg"] = Image;
        await app.Get<ImageLoader>().LoadAsync("/a.jpg", W342);
        app.Net.HoldImages = new TaskCompletionSource();
        var loading = app.Get<ImageLoader>().LoadAsync("/b.jpg", W342);
        await AppHarness.WaitAsync(() => app.Net.ImageRequests.Contains("w342/b.jpg"));
        var file = Assert.Single(Directory.GetFiles(Path.Combine(app.Library.Data.CacheDirectory, "images")));

        await using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
            app.Get<SettingsViewModel>().ClearCacheCommand.Execute(null);

        // Só o Windows impede apagar um arquivo aberto.
        Assert.Equal(OperatingSystem.IsWindows() ? "Parte do cache está em uso. Tente de novo." : "Cache do TMDb limpo.",
            app.Get<ShellServices>().Toast!.Message);
        app.Net.HoldImages.SetResult();
        await loading;
    });

    /// <summary>Uma imagem com detalhes, para o conteúdo não caber todo no começo do arquivo.</summary>
    private static byte[] Photo(SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(200, 300);
        for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++)
                bitmap.SetPixel(x, y, new SKColor((byte)(x * y), (byte)(x + y), (byte)(x ^ y)));
        using var data = bitmap.Encode(format, 90);
        return data.ToArray();
    }

    private sealed class ManualClock : TimeProvider
    {
        public TimeSpan Now { get; set; } = TimeSpan.FromHours(1);

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Now.Ticks;
    }

    private ImageCache Disk() => new(Path.Combine(_library.Data.CacheDirectory, "images"), ImageCache.DefaultMaxBytes);

    private ImageLoader New() => new(_http, Disk());
}
