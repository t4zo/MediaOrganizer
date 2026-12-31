using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.VisualTree;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.Core.Metadata;

namespace MediaOrganizer.App.Tests;

public sealed class PosterImageTests : IDisposable
{
    private readonly TempLibrary _library = new();
    private readonly FakeTmdb _tmdb = new();
    private readonly FakeNet _net;
    private readonly HttpClient _http;

    public PosterImageTests()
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

    /// <summary>Todos os cartões existem ao mesmo tempo (sem virtualização); só os que aparecem pedem imagem e a seguram.</summary>
    [Fact]
    public Task OnlyVisiblePostersLoad() => Ui.Run(async () =>
    {
        for (var i = 0; i < 500; i++) _net.Images[$"w154/{i}.jpg"] = AppHarness.SolidImage(4, 6, Colors.Red);
        var cards = new WrapPanel();
        for (var i = 0; i < 500; i++) cards.Children.Add(new PosterImage { Path = $"/{i}.jpg", Width = 100, Height = 150 });
        var scroll = new ScrollViewer { Content = cards };
        var window = Show(scroll);
        var posters = cards.Children.Cast<PosterImage>().ToList();

        await AppHarness.WaitAsync(() => posters[0].Source is not null);
        Assert.InRange(_net.ImageRequests.Count, 12, 40);

        scroll.Offset = new Vector(0, 5000);
        await AppHarness.WaitAsync(() => posters.Count(p => p.Source is not null) >= 12 && posters[0].Source is null);
        Assert.InRange(_net.ImageRequests.Count, 24, 80);

        scroll.Offset = default;
        AppHarness.Pump();
        Assert.NotNull(posters[0].Source); // de volta à tela, vem da memória na mesma hora
        window.Close();
    });

    [Fact]
    public Task LateAnswerDoesNotReplaceTheCurrentPoster() => Ui.Run(async () =>
    {
        _net.Images["w154/1.jpg"] = AppHarness.SolidImage(4, 6, Colors.Red);
        _net.Images["w154/2.jpg"] = AppHarness.SolidImage(4, 6, Colors.Blue);
        _net.HoldImages = new TaskCompletionSource();
        var poster = new PosterImage { Path = "/1.jpg", Width = 100, Height = 150 };
        var window = Show(poster);
        await AppHarness.WaitAsync(() => _net.ImageRequests.Count == 1);

        poster.Path = "/2.jpg";
        await AppHarness.WaitAsync(() => _net.ImageRequests.Count == 2);
        _net.HoldImages.SetResult();
        await AppHarness.WaitAsync(() => poster.Source is not null);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Equal(Colors.Blue, Pixels.At(window, poster.TranslatePoint(new Point(50, 75), window)!.Value));
        window.Close();
    });

    [Fact]
    public Task ShowsTheIconWithoutAnImage() => Ui.Run(async () =>
    {
        _net.Images["w154/1.jpg"] = AppHarness.SolidImage(4, 6, Colors.Red);
        var poster = new PosterImage { Icon = Icons.Tv, Width = 100, Height = 150 };
        var window = Show(poster);
        var icon = poster.GetVisualDescendants().OfType<PathIcon>().Single();
        Assert.True(icon.IsEffectivelyVisible);

        poster.Path = "/1.jpg";
        await AppHarness.WaitAsync(() => poster.Source is not null);
        Assert.False(icon.IsEffectivelyVisible);

        poster.Path = "/nao-existe.jpg";
        await AppHarness.WaitAsync(() => _net.ImageRequests.Count == 2);
        Assert.True(icon.IsEffectivelyVisible);
        window.Close();
    });

    [Fact]
    public Task LeavingTheScreenReleasesTheImage() => Ui.Run(async () =>
    {
        _net.Images["w154/1.jpg"] = AppHarness.SolidImage(4, 6, Colors.Red);
        var poster = new PosterImage { Path = "/1.jpg", Width = 100, Height = 150 };
        var window = Show(poster);
        await AppHarness.WaitAsync(() => poster.Source is not null);

        window.Content = null;

        Assert.Null(poster.Source);
        window.Content = poster;
        AppHarness.Pump();
        Assert.NotNull(poster.Source);
        window.Close();
    });

    private Window Show(Control content)
    {
        var window = new Window { Width = 400, Height = 450, Content = content };
        PosterImage.SetLoader(window, new ImageLoader(_http, new ImageCache(Path.Combine(_library.Data.CacheDirectory, "images"), ImageCache.DefaultMaxBytes)));
        window.Show();
        AppHarness.Pump();
        return window;
    }
}
