using System.Net;
using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.Planning;

namespace MediaOrganizer.Core.Tests;

/// <summary>Renomear sem o TMDb: sem chave, sem internet ou com o que sobrou no cache.</summary>
public sealed class FileTitlesTests : IDisposable
{
    private readonly TempLibrary _library = new();
    private readonly FakeTmdb _tmdb = new();

    public void Dispose() => _library.Dispose();

    private MetadataCache Cache(TimeSpan? timeToLive = null) => new(_library.Data.CacheDirectory, timeToLive ?? TimeSpan.FromDays(7));

    private void DarkShow() => _tmdb
        .Search("Dark", "en-US", (70523, "Dark", "Dark", "de"))
        .Show(70523, "Dark", "Dark", "de")
        .Season(70523, 1, "de", (1, "Geheimnisse"), (2, "Lügen"));

    [Fact]
    public async Task RenamesWithoutKeyOrNetworkAndCanBeUndone()
    {
        _library.File("Breaking Bad/Breaking Bad (2008) - S01E01 - Pilot (1080p BluRay x265 Silence).mkv");
        _library.File("Breaking Bad/Breaking Bad (2008) - S01E01 - Pilot (1080p BluRay x265 Silence).en.srt");
        _library.File("Breaking Bad/S01/Breaking.Bad.S01E02.1080p.BluRay.x265-GRP.mkv");
        var before = _library.Files();
        var harness = new Harness(_library, _tmdb, apiKey: null);

        var plan = Assert.Single(await harness.AnalyzeAsync(offline: true));

        Assert.Equal(FolderStatus.Changes, plan.Status);
        Assert.True(plan.TitlesFromFiles);
        Assert.Null(plan.Match);
        Assert.Contains(plan.Items, i => i.Status == ItemStatus.Warning && i.TargetPath.EndsWith("Breaking Bad S01E02.mkv", StringComparison.Ordinal));

        var result = harness.Apply(plan);
        Assert.Equal(
        [
            "Breaking Bad/Breaking Bad S01E01 - Pilot.en.srt",
            "Breaking Bad/Breaking Bad S01E01 - Pilot.mkv",
            "Breaking Bad/S01/Breaking Bad S01E02.mkv",
        ], _library.Files());
        Assert.Empty(_tmdb.Requests);

        harness.Executor.Undo(result.Journal);
        Assert.Equal(before, _library.Files());
    }

    [Fact]
    public async Task FolderRenamedFromFileNamesStillGetsOfficialTitlesLater()
    {
        DarkShow();
        _library.File("Dark/Dark.S01E01.Secrets.1080p.mkv");
        var harness = new Harness(_library, _tmdb);

        harness.Apply(Assert.Single(await harness.AnalyzeAsync(offline: true)));
        Assert.Equal(["Dark/Dark S01E01 - Secrets.mkv"], _library.Files());

        var again = Assert.Single(await harness.AnalyzeAsync(offline: true));
        Assert.Equal(FolderStatus.NoChanges, again.Status);
        Assert.Equal(0, harness.Processed.Count);

        harness.Apply(Assert.Single(await harness.AnalyzeAsync()));
        Assert.Equal(["Dark/Dark S01E01 - Geheimnisse.mkv"], _library.Files());
        Assert.Equal(FolderStatus.AlreadyProcessed, Assert.Single(await harness.AnalyzeAsync(offline: true)).Status);
    }

    [Fact]
    public async Task NetworkFailureIsReportedInsteadOfSwitchingToFileNames()
    {
        _library.File("Dark/Dark.S01E01.Secrets.1080p.mkv");
        _tmdb.Offline = true;
        var harness = new Harness(_library, _tmdb);

        var plan = Assert.Single(await harness.AnalyzeAsync());

        Assert.Equal(FolderStatus.TmdbUnavailable, plan.Status);
        Assert.Empty(plan.Items);
        Assert.False(plan.TitlesFromFiles);
    }

    [Fact]
    public async Task ServerErrorIsAlsoTmdbUnavailable()
    {
        _library.File("Dark/Dark.S01E01.1080p.mkv");
        _tmdb.Failure = HttpStatusCode.ServiceUnavailable;

        Assert.Equal(FolderStatus.TmdbUnavailable, Assert.Single(await new Harness(_library, _tmdb).AnalyzeAsync()).Status);
    }

    [Fact]
    public async Task TimeoutsFromTheResilienceHandlerAreTmdbUnavailable()
    {
        _library.File("Dark/Dark.S01E01.1080p.mkv");

        Assert.Equal(FolderStatus.TmdbUnavailable, Assert.Single(await new Harness(_library, new BrokenHandler()).AnalyzeAsync()).Status);
    }

    [Fact]
    public async Task AfterLosingTheConnectionTheOtherFoldersDoNotRetry()
    {
        for (var i = 0; i < 40; i++) _library.File($"Show {i:00}/Show.{i:00}.S01E01.1080p.mkv");
        _tmdb.Offline = true;

        var plans = await new Harness(_library, _tmdb).AnalyzeAsync();

        Assert.Equal(40, plans.Count);
        Assert.All(plans, p => Assert.Equal(FolderStatus.TmdbUnavailable, p.Status));
        Assert.InRange(_tmdb.Requests.Count, 1, 8); // só as pastas que já estavam em andamento (4 em paralelo)
    }

    [Fact]
    public async Task OfflineUsesOfficialTitlesFromExpiredCache()
    {
        DarkShow();
        _library.File("Dark/Dark.S01E01.Secrets.1080p.mkv");
        await new Harness(_library, _tmdb, Cache()).AnalyzeAsync();
        var requests = _tmdb.Requests.Count;

        // Nova sessão, com o cache vencido e sem chave.
        var expired = Cache(TimeSpan.Zero);
        var plan = Assert.Single(await new Harness(_library, _tmdb, expired, apiKey: null).AnalyzeAsync(offline: true));

        Assert.False(plan.TitlesFromFiles);
        Assert.EndsWith("Dark S01E01 - Geheimnisse.mkv", Assert.Single(plan.Items).TargetPath, StringComparison.Ordinal);
        Assert.Equal(requests, _tmdb.Requests.Count);

        // Com a conexão de volta, a resposta vencida é buscada de novo.
        await new Harness(_library, _tmdb, expired).AnalyzeAsync();
        Assert.True(_tmdb.Requests.Count > requests);
    }

    [Fact]
    public async Task IncompleteCacheFallsBackToFileNamesForTheWholeFolder()
    {
        DarkShow();
        _library.File("Dark/Dark.S01E01.Secrets.1080p.mkv");
        await new Harness(_library, _tmdb, Cache()).AnalyzeAsync();
        _library.File("Dark/Dark.S02E01.Beginnings.and.Endings.1080p.mkv"); // temporada que não está no cache

        var plan = Assert.Single(await new Harness(_library, _tmdb, Cache()).AnalyzeAsync(offline: true));

        Assert.True(plan.TitlesFromFiles);
        Assert.Equal(["Dark S01E01 - Secrets.mkv", "Dark S02E01 - Beginnings and Endings.mkv"],
            plan.Items.Select(i => Path.GetFileName(i.TargetPath)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task NamesAlreadyInStandardAreNeverMadeWorse()
    {
        _library.File("Dept. Q/Dept. Q S01E01 - Mr. Smith.mkv");
        _library.File("Dept. Q/Dept. Q S01E02 - Proper.mkv");
        _library.File("Dept. Q/Dept. Q S01E02 - Proper.en.srt");
        _library.File("Dept. Q/Dept.Q.S01E03.New.One.1080p.x265-GRP.mkv");
        var harness = new Harness(_library, _tmdb, apiKey: null);

        var items = Assert.Single(await harness.AnalyzeAsync(offline: true)).Items.ToDictionary(i => Path.GetFileName(i.SourcePath));

        Assert.Equal(ItemStatus.Unchanged, items["Dept. Q S01E01 - Mr. Smith.mkv"].Status);
        // "Proper" também é tag de release: a sugestão existe, mas começa desmarcada (vídeo e legenda).
        Assert.True(items["Dept. Q S01E02 - Proper.mkv"].NeedsConfirmation);
        Assert.True(items["Dept. Q S01E02 - Proper.en.srt"].NeedsConfirmation);
        // O nome da série segue a grafia dos arquivos que já estão no padrão.
        Assert.Equal("Dept. Q S01E03 - New One.mkv", Path.GetFileName(items["Dept.Q.S01E03.New.One.1080p.x265-GRP.mkv"].TargetPath));
        Assert.False(items["Dept.Q.S01E03.New.One.1080p.x265-GRP.mkv"].NeedsConfirmation);
    }

    [Theory]
    [InlineData("Dept. Q", "Dept.Q.S01E01.1080p.mkv", "Dept. Q S01E01.mkv")]          // grafia da pasta
    [InlineData("Better.Call.Saul.S01", "Better.Call.Saul.S01E01.1080p.mkv", "Better Call Saul S01E01.mkv")]
    [InlineData("Band of Brothers", "E01.mkv", "Band of Brothers S01E01.mkv")]          // arquivo sem o nome da série
    [InlineData("Round 6", "Squid.Game.S01E01.1080p.mkv", "Squid Game S01E01.mkv")]     // nomes diferentes: vale o do arquivo
    public async Task ChoosesTheShowName(string folder, string file, string expected)
    {
        _library.File($"{folder}/{file}");

        var plan = Assert.Single(await new Harness(_library, _tmdb, apiKey: null).AnalyzeAsync(offline: true));

        Assert.Equal(expected, Path.GetFileName(Assert.Single(plan.Items).TargetPath));
    }

    [Fact]
    public async Task ConflictsAreStillBlocked()
    {
        _library.File("Dark/Dark.S01E01.720p.mkv");
        _library.File("Dark/Dark.S01E01.1080p.mkv");

        var plan = Assert.Single(await new Harness(_library, _tmdb, apiKey: null).AnalyzeAsync(offline: true));

        Assert.Equal(FolderStatus.NeedsReview, plan.Status);
        Assert.All(plan.Items, i => Assert.Equal(ItemStatus.Conflict, i.Status));
    }

    [Fact]
    public async Task RenamesMoviesWithYearAndAsksAboutTheOthers()
    {
        _library.File("Inception.2010.1080p.BluRay.x264-GRP/Inception.2010.1080p.BluRay.x264-GRP.mkv");
        _library.File("Cidade.de.Deus.2002.720p.BRRip.mkv");
        _library.File("Cidade.de.Deus.2002.720p.BRRip.pt-BR.srt");
        _library.File("Blade.Runner.2049.1080p.mkv");
        var harness = new Harness(_library, _tmdb, apiKey: null);

        var plans = await harness.AnalyzeAsync(MediaKind.Movie, offline: true);
        foreach (var plan in plans.Where(p => !p.Items.Any(i => i.NeedsConfirmation))) harness.Apply(plan);

        Assert.Equal(
        [
            "Blade.Runner.2049.1080p.mkv",
            "Cidade de Deus (2002)/Cidade de Deus (2002).mkv",
            "Cidade de Deus (2002)/Cidade de Deus (2002).pt-BR.srt",
            "Inception (2010)/Inception (2010).mkv",
        ], _library.Files());
        var unknownYear = Assert.Single(plans, p => p.Items.Any(i => i.NeedsConfirmation));
        Assert.EndsWith("Blade Runner 2049.mkv", Assert.Single(unknownYear.Items).TargetPath, StringComparison.Ordinal);
    }

    /// <summary>O handler de resiliência do app lança exceções que não são <see cref="HttpRequestException"/>.</summary>
    private sealed class BrokenHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The operation didn't complete within the allowed timeout.");
    }
}
