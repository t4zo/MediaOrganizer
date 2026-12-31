using Avalonia.Media;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.State;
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
    public Task FailureIsTriedAgain() => Ui.Run(async () =>
    {
        var loader = New();
        Assert.Null(await loader.LoadAsync("/falha.jpg", W342));
        _net.Images["w342/falha.jpg"] = Image;

        Assert.NotNull(await loader.LoadAsync("/falha.jpg", W342));
    });

    [Fact]
    public Task DamagedFileIsDownloadedAgain() => Ui.Run(async () =>
    {
        _net.Images["w342/cortada.jpg"] = Image;
        Disk().Set("w342/cortada.jpg", Image[..40]);

        Assert.NotNull(await New().LoadAsync("/cortada.jpg", W342));

        Assert.Equal(Image, Disk().Get("w342/cortada.jpg"));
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

    private ImageCache Disk() => new(Path.Combine(_library.Data.CacheDirectory, "images"), ImageCache.DefaultMaxBytes);

    private ImageLoader New() => new(_http, Disk());
}
