using Avalonia.Media;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.Core.Metadata;

namespace MediaOrganizer.App.Tests;

public sealed class PageArtTests : IDisposable
{
    private readonly TempLibrary _library = new();
    private readonly SlowImages _net = new();
    private readonly HttpClient _http;
    private readonly PageArt _art;

    public PageArtTests()
    {
        _http = new HttpClient(_net);
        _art = new PageArt(new ImageLoader(_http, new ImageCache(Path.Combine(_library.Data.CacheDirectory, "images"), ImageCache.DefaultMaxBytes)));
    }

    public void Dispose()
    {
        _http.Dispose();
        _net.Dispose();
        _library.Dispose();
    }

    [Fact]
    public Task TheLastRequestWins() => Ui.Run(async () =>
    {
        var a = _art.ShowAsync("/a.jpg");
        var b = _art.ShowAsync("/b.jpg");
        _net.Release("w1280/b.jpg", width: 20);
        await b;
        Assert.Equal(20, _art.Backdrop!.PixelSize.Width);

        _net.Release("w1280/a.jpg", width: 10);
        await a;

        Assert.Equal(20, _art.Backdrop!.PixelSize.Width);
    });

    [Fact]
    public Task WithoutPathThereIsNoBackdrop() => Ui.Run(async () =>
    {
        _net.Release("w1280/a.jpg", width: 10);
        await _art.ShowAsync("/a.jpg");
        Assert.NotNull(_art.Backdrop);

        await _art.ShowAsync(null);

        Assert.Null(_art.Backdrop);
    });

    [Fact]
    public Task SlowImageDoesNotLeaveThePreviousTitlesArt() => Ui.Run(async () =>
    {
        _net.Release("w1280/a.jpg", width: 10);
        await _art.ShowAsync("/a.jpg");

        var b = _art.ShowAsync("/b.jpg");
        Assert.NotNull(_art.Backdrop); // uma troca rápida não pisca
        await AppHarness.WaitAsync(() => _art.Backdrop is null);
        _net.Release("w1280/b.jpg", width: 20);
        await b;

        Assert.Equal(20, _art.Backdrop!.PixelSize.Width);
    });

    [Fact]
    public Task ReflectsUpToTwoPosters() => Ui.Run(async () =>
    {
        foreach (var (name, width) in new[] { ("a", 10), ("b", 20), ("c", 30) }) _net.Release($"w154/{name}.jpg", width);

        await _art.ReflectAsync([null, "/a.jpg", "/falha.jpg", "/b.jpg", "/c.jpg"]);
        Assert.Equal([10], _art.MenuPosters.Select(p => p.PixelSize.Width));

        await _art.ReflectAsync(["/a.jpg", "/b.jpg"]);
        Assert.Equal([10, 20], _art.MenuPosters.Select(p => p.PixelSize.Width));

        await _art.ReflectAsync([]);
        Assert.Empty(_art.MenuPosters);
    });

    /// <summary>Cada imagem só responde depois de liberada; "falha" responde com erro.</summary>
    private sealed class SlowImages : HttpMessageHandler
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, TaskCompletionSource<byte[]>> _answers = new();

        public void Release(string key, int width) => Answer(key).SetResult(AppHarness.SolidImage(width, 10, Colors.Red));

        private TaskCompletionSource<byte[]> Answer(string key) =>
            _answers.GetOrAdd(key, _ => new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var key = request.RequestUri!.AbsolutePath["/t/p/".Length..];
            if (key.Contains("falha", StringComparison.Ordinal)) throw new HttpRequestException("sem rede");
            return new HttpResponseMessage { Content = new ByteArrayContent(await Answer(key).Task.WaitAsync(cancellationToken)) };
        }
    }
}
