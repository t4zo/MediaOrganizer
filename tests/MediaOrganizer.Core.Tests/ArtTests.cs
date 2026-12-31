using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.Planning;
using MediaOrganizer.Core.State;

namespace MediaOrganizer.Core.Tests;

/// <summary>Os caminhos do pôster e do fundo no TMDb, usados como arte das telas.</summary>
public sealed class ArtTests : IDisposable
{
    private static readonly MediaArt Art = new("/capa.jpg", "/fundo.jpg");

    private readonly TempLibrary _library = new();
    private readonly FakeTmdb _tmdb = new();

    public ArtTests()
    {
        _tmdb
            .Search("Dark", "en-US", (70523, "Dark", "Dark", "de"))
            .Show(70523, "Dark", "Dark", "de", poster: "/capa.jpg", backdrop: "/fundo.jpg")
            .Season(70523, 1, "de", (1, "Geheimnisse"));
        _library.File("Dark/Dark S01E01 - Geheimnisse.mkv");
    }

    public void Dispose()
    {
        _tmdb.Dispose();
        _library.Dispose();
    }

    [Fact]
    public async Task ReadsBackdropFromTmdb()
    {
        var plan = Assert.Single(await new Harness(_library, _tmdb).AnalyzeAsync());

        Assert.Equal(Art, plan.Art);
    }

    [Fact]
    public async Task ReadsBackdropOfMovies()
    {
        const string Movie = """
            "id":27205,"title":"Inception","original_title":"Inception","original_language":"en","release_date":"2010-07-15","poster_path":"/p.jpg","backdrop_path":"/b.jpg"
            """;
        _tmdb.Route("search/movie?query=Inception&", $$"""{"results":[{{{Movie}},"popularity":80}]}""").Route("movie/27205?language=en-US", $$"""{{{Movie}}}""");
        using var http = new HttpClient(_tmdb);
        var matcher = new MediaMatcher(new TmdbClient(http, () => "test-key"));

        var found = Assert.Single(await matcher.SearchAsync(MediaKind.Movie, "Inception", null, "en-US", TestContext.Current.CancellationToken));
        var details = await matcher.GetDetailsAsync(MediaKind.Movie, 27205, TestContext.Current.CancellationToken);

        Assert.Equal(new MediaArt("/p.jpg", "/b.jpg"), found.Art);
        Assert.Equal(new MediaArt("/p.jpg", "/b.jpg"), details!.Art);
    }

    [Fact]
    public async Task SavesArtWhenProcessed()
    {
        var harness = new Harness(_library, _tmdb);

        var plan = Assert.Single(await harness.AnalyzeAsync());

        Assert.Equal("/capa.jpg", harness.Processed.Get(plan.Folder.Key)!.PosterPath);
        Assert.Equal("/fundo.jpg", harness.Processed.Get(plan.Folder.Key)!.BackdropPath);
    }

    [Fact]
    public async Task SavesArtWhenApplied()
    {
        _library.File("Dark/Season 1/Dark.S01E01.1080p.mp4");
        File.Delete(Path.Combine(_library.Root, "Dark", "Dark S01E01 - Geheimnisse.mkv"));
        var harness = new Harness(_library, _tmdb);

        harness.Apply(Assert.Single(await harness.AnalyzeAsync()));

        Assert.Equal(Art, Assert.Single(await harness.AnalyzeAsync()).Art);
    }

    [Fact]
    public async Task AlreadyProcessedFolderKeepsArt()
    {
        await new Harness(_library, _tmdb).AnalyzeAsync();
        var requestsBefore = _tmdb.Requests.Count;

        var second = Assert.Single(await new Harness(_library, _tmdb).AnalyzeAsync());

        Assert.Null(second.Match);
        Assert.Equal(FolderStatus.AlreadyProcessed, second.Status);
        Assert.Equal(Art, second.Art);
        Assert.Equal(requestsBefore, _tmdb.Requests.Count);
    }

    /// <summary>Quem já usava o app tem registros sem os caminhos: eles saem do cache, mesmo vencido, sem usar a rede.</summary>
    [Fact]
    public async Task OldEntryUsesExpiredCache()
    {
        var harness = new Harness(_library, _tmdb, new MetadataCache(_library.Data.CacheDirectory, TimeSpan.Zero));
        await harness.AnalyzeAsync();
        ForgetArt(harness);
        var requestsBefore = _tmdb.Requests.Count;

        harness = new Harness(_library, _tmdb, new MetadataCache(_library.Data.CacheDirectory, TimeSpan.Zero));
        var plan = Assert.Single(await harness.AnalyzeAsync());

        Assert.Equal(FolderStatus.AlreadyProcessed, plan.Status);
        Assert.Equal("/fundo.jpg", plan.Art!.BackdropPath);
        Assert.Equal(requestsBefore, _tmdb.Requests.Count);
    }

    [Fact]
    public async Task OldEntryWithoutCacheHasNoArt()
    {
        var harness = new Harness(_library, _tmdb);
        await harness.AnalyzeAsync();
        ForgetArt(harness);
        _tmdb.Requests.Clear();

        var plan = Assert.Single(await harness.AnalyzeAsync());

        Assert.Equal(FolderStatus.AlreadyProcessed, plan.Status);
        Assert.Null(plan.Art);
        Assert.Empty(_tmdb.Requests);
    }

    /// <summary>A capa é decoração: um arquivo do cache que não pode ser lido não interrompe a análise.</summary>
    [Fact]
    public async Task OldEntryWithUnreadableCacheHasNoArt()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Usa as permissões de arquivo do Linux e do macOS.");
            return;
        }
        var harness = new Harness(_library, _tmdb, new MetadataCache(_library.Data.CacheDirectory, MetadataCache.DefaultTimeToLive));
        await harness.AnalyzeAsync();
        ForgetArt(harness);
        var files = Directory.GetFiles(_library.Data.CacheDirectory);
        foreach (var file in files) File.SetUnixFileMode(file, UnixFileMode.None);
        Assert.SkipWhen(CanRead(files[0]), "O administrador lê qualquer arquivo.");

        harness = new Harness(_library, _tmdb, new MetadataCache(_library.Data.CacheDirectory, MetadataCache.DefaultTimeToLive));
        var plan = Assert.Single(await harness.AnalyzeAsync());

        Assert.Equal(FolderStatus.AlreadyProcessed, plan.Status);
        Assert.Null(plan.Art);
    }

    private static bool CanRead(string file)
    {
        try
        {
            File.ReadAllBytes(file);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    [Fact]
    public void SubtitleDownloadPreservesArt()
    {
        var folder = Assert.Single(new Harness(_library, _tmdb).Analyzer.Scan(_library.Root, MediaKind.Series));
        var processed = new ProcessedStore(_library.Data);

        processed.MarkProcessed(folder, 70523, Art);
        processed.MarkProcessed(folder, 70523);

        Assert.Equal(Art.PosterPath, processed.Get(folder.Key)!.PosterPath);
        Assert.Equal(Art.BackdropPath, processed.Get(folder.Key)!.BackdropPath);
    }

    [Fact]
    public void OtherTitleDropsOldArt()
    {
        var folder = Assert.Single(new Harness(_library, _tmdb).Analyzer.Scan(_library.Root, MediaKind.Series));
        var processed = new ProcessedStore(_library.Data);

        processed.MarkProcessed(folder, 70523, Art);
        processed.MarkProcessed(folder, 1);

        Assert.Null(processed.Get(folder.Key)!.PosterPath);
        Assert.Null(processed.Get(folder.Key)!.BackdropPath);
    }

    [Theory]
    [InlineData(TmdbImageSize.W154, "https://image.tmdb.org/t/p/w154/capa.jpg")]
    [InlineData(TmdbImageSize.W342, "https://image.tmdb.org/t/p/w342/capa.jpg")]
    [InlineData(TmdbImageSize.W1280, "https://image.tmdb.org/t/p/w1280/capa.jpg")]
    public void ImageUrlHasTheSize(TmdbImageSize size, string url) => Assert.Equal(url, TmdbImages.Url("/capa.jpg", size));

    /// <summary>Reescreve <c>processed.json</c> como uma versão anterior do app o gravava.</summary>
    private void ForgetArt(Harness harness)
    {
        var folder = Assert.Single(harness.Analyzer.Scan(_library.Root, MediaKind.Series));
        harness.Processed.Remove([folder.Key]);
        harness.Processed.MarkProcessed(folder, 70523);
    }
}
