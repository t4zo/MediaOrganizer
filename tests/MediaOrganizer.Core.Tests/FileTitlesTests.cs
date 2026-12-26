using System.Net;
using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.Planning;
using MediaOrganizer.Core.Scanning;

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

    /// <summary>Nome atual → nome sugerido e se começa desmarcado.</summary>
    private async Task<Dictionary<string, (string Name, bool NeedsConfirmation)>> OfflineItemsAsync(MediaKind kind = MediaKind.Series) =>
        Assert.Single(await new Harness(_library, _tmdb, apiKey: null).AnalyzeAsync(kind, offline: true)).Items
            .ToDictionary(i => Path.GetFileName(i.SourcePath), i => (Path.GetFileName(i.TargetPath), i.NeedsConfirmation));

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
    public async Task AfterServerErrorsTheOtherFoldersDoNotRetry()
    {
        for (var i = 0; i < 40; i++) _library.File($"Show {i:00}/Show.{i:00}.S01E01.1080p.mkv");
        _tmdb.Failure = HttpStatusCode.ServiceUnavailable;

        var plans = await new Harness(_library, _tmdb).AnalyzeAsync();

        Assert.All(plans, p => Assert.Equal(FolderStatus.TmdbUnavailable, p.Status));
        Assert.InRange(_tmdb.Requests.Count, 1, 8);
    }

    [Fact]
    public async Task TitlesFromTheCacheAreUpdatedWhenTheConnectionReturns()
    {
        // Título antigo no cache, que venceu.
        var old = new FakeTmdb().Search("Dark", "en-US", (70523, "Dark", "Dark", "de")).Show(70523, "Dark", "Dark", "de").Season(70523, 1, "de", (1, "Verschwunden"));
        _library.File("Dark/Dark.S01E01.Secrets.1080p.mkv");
        await new Harness(_library, old, Cache()).AnalyzeAsync();

        var harness = new Harness(_library, _tmdb, Cache(TimeSpan.Zero));
        var offline = Assert.Single(await harness.AnalyzeAsync(offline: true));
        Assert.True(offline.TitlesFromCache);
        harness.Apply(offline);
        Assert.Equal(["Dark/Dark S01E01 - Verschwunden.mkv"], _library.Files());
        Assert.Equal(FolderStatus.NoChanges, Assert.Single(await harness.AnalyzeAsync(offline: true)).Status);
        Assert.Equal(0, harness.Processed.Count);

        DarkShow();
        harness.Apply(Assert.Single(await harness.AnalyzeAsync()));

        Assert.Equal(["Dark/Dark S01E01 - Geheimnisse.mkv"], _library.Files());
        Assert.Equal(1, harness.Processed.Count);
    }

    [Fact]
    public async Task TruncatedCacheIsTreatedAsMissing()
    {
        DarkShow();
        _library.File("Dark/Dark.S01E01.Secrets.1080p.mkv");
        await new Harness(_library, _tmdb, Cache()).AnalyzeAsync();
        foreach (var file in Directory.GetFiles(_library.Data.CacheDirectory))
        {
            var json = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(file, json[..(json.Length / 2)], TestContext.Current.CancellationToken);
        }

        Assert.True(Assert.Single(await new Harness(_library, _tmdb, Cache(), apiKey: null).AnalyzeAsync(offline: true)).TitlesFromFiles);

        var online = Assert.Single(await new Harness(_library, _tmdb, Cache()).AnalyzeAsync());
        Assert.EndsWith("Dark S01E01 - Geheimnisse.mkv", Assert.Single(online.Items).TargetPath, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChosenMatchFollowsAMovieRenamedFromFileNames()
    {
        _library.File("Solaris.2002.1080p/Solaris.2002.1080p.mkv");
        var harness = new Harness(_library, _tmdb, apiKey: null);
        harness.Settings.SetMatch("Movie/Solaris.2002.1080p", 593);

        harness.Apply(Assert.Single(await harness.AnalyzeAsync(MediaKind.Movie, offline: true)));

        Assert.Equal(["Solaris (2002)/Solaris (2002).mkv"], _library.Files());
        Assert.Equal(593, harness.Settings.GetMatch("Movie/Solaris (2002)"));
        Assert.Equal(0, harness.Processed.Count);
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
    [InlineData("Breaking.Bad.S01.1080p.BluRay", "S01E01.mkv", "Breaking Bad S01E01.mkv")] // sem a temporada da pasta
    [InlineData("Breaking Bad - Season 1", "S01E01.mkv", "Breaking Bad S01E01.mkv")]
    [InlineData("Dark (1ª Temporada)", "S01E01.mkv", "Dark S01E01.mkv")]
    [InlineData("Breaking Bad S01-S05 DUAL 1080p", "S01E01.mkv", "Breaking Bad S01E01.mkv")]
    [InlineData("Blade Runner 2099", "S01E01.mkv", "Blade Runner 2099 S01E01.mkv")]     // ano futuro faz parte do nome
    [InlineData("Dark Matter (2024)", "S01E01.mkv", "Dark Matter S01E01.mkv")]
    [InlineData("1923", "S01E01.mkv", "1923 S01E01.mkv")]
    [InlineData("The Extended Family", "S01E01.mkv", "The Extended Family S01E01.mkv")]
    [InlineData("Frieren", "[SubsPlease] S01E01 (1080p).mkv", "Frieren S01E01.mkv")]    // só o grupo, sem o nome da série
    public async Task ChoosesTheShowName(string folder, string file, string expected)
    {
        _library.File($"{folder}/{file}");

        var plan = Assert.Single(await new Harness(_library, _tmdb, apiKey: null).AnalyzeAsync(offline: true));

        Assert.Equal(expected, Path.GetFileName(Assert.Single(plan.Items).TargetPath));
    }

    [Fact]
    public async Task FilesFromAnotherShowKeepTheirOwnNameAndStartUnselected()
    {
        _library.File("Novos/Dark.S01E01.Secrets.1080p.mkv");
        _library.File("Novos/Dark.S01E02.Lies.1080p.mkv");
        _library.File("Novos/Friends.S02E01.Pilot.1080p.mkv");
        _library.File("Novos/Friends.S02E01.Pilot.1080p.en.srt");

        var items = await OfflineItemsAsync();

        Assert.Equal(("Dark S01E01 - Secrets.mkv", false), items["Dark.S01E01.Secrets.1080p.mkv"]);
        Assert.Equal(("Friends S02E01 - Pilot.mkv", true), items["Friends.S02E01.Pilot.1080p.mkv"]);
        Assert.Equal(("Friends S02E01 - Pilot.en.srt", true), items["Friends.S02E01.Pilot.1080p.en.srt"]);
    }

    [Fact]
    public async Task OneFileInStandardDoesNotNameTheOthers()
    {
        _library.File("Novos/Dark S01E01 - Secrets.mkv");
        _library.File("Novos/Friends.S01E01.1080p.mkv");
        _library.File("Novos/Friends.S01E02.1080p.mkv");

        var items = await OfflineItemsAsync();

        Assert.Equal(("Friends S01E01.mkv", false), items["Friends.S01E01.1080p.mkv"]);
        Assert.Equal(("Friends S01E02.mkv", false), items["Friends.S01E02.1080p.mkv"]);
        Assert.Equal("Dark S01E01 - Secrets.mkv", items["Dark S01E01 - Secrets.mkv"].Name);
    }

    [Fact]
    public async Task SpellingAndYearDoNotMakeAnotherShow()
    {
        _library.File("Doctor Who/Doctor Who (2005) S01E01 - Rose.mkv");
        _library.File("Doctor Who/Doctor.Who.2005.S01E02.The.End.of.the.World.1080p.mkv");
        _library.File("Doctor Who/doctor-who.S01E03.1080p.mkv");

        var items = await OfflineItemsAsync();

        Assert.Equal(("Doctor Who (2005) S01E02 - The End of the World.mkv", false), items["Doctor.Who.2005.S01E02.The.End.of.the.World.1080p.mkv"]);
        Assert.Equal(("Doctor Who (2005) S01E03.mkv", false), items["doctor-who.S01E03.1080p.mkv"]);
    }

    [Theory]
    [InlineData("Show.S01E05.The.Internal.Investigation.1080p.mkv", "Show S01E05 - The Internal Investigation.mkv", true)]
    [InlineData("Show.S01E06.Proper.Etiquette.1080p.mkv", "Show S01E06 - Proper Etiquette.mkv", true)]
    [InlineData("Show.S01E07.Going.Internal.mkv", "Show S01E07 - Going.mkv", true)]     // sem outra tag, pode ser o título
    [InlineData("Show.S01E08.Dual.1080p.mkv", "Show S01E08.mkv", true)]
    [InlineData("Show.S01E09.Secrets.PROPER.DUAL.1080p.mkv", "Show S01E09 - Secrets.mkv", false)]
    public async Task WordsThatAreAlsoTagsNeedConfirmation(string file, string expected, bool needsConfirmation)
    {
        _library.File($"Show/{file}");

        Assert.Equal((expected, needsConfirmation), (await OfflineItemsAsync())[file]);
    }

    [Fact]
    public async Task ShowNamedAfterATagIsStillInStandard()
    {
        _library.File("Extended Family/Extended Family S01E05 - The Proper Way.mkv");
        _library.File("Extended Family/Extended Family S01E06 - The DVD.mkv");

        var items = await OfflineItemsAsync();

        Assert.Equal("Extended Family S01E05 - The Proper Way.mkv", items["Extended Family S01E05 - The Proper Way.mkv"].Name);
        Assert.True(items["Extended Family S01E06 - The DVD.mkv"].NeedsConfirmation);
    }

    [Theory]
    [InlineData("Filmes 2023", "Oppenheimer.2023.1080p.BluRay.mkv", "Oppenheimer (2023).mkv", true)]
    [InlineData("Cidade de Deus (2002)", "City.of.God.2002.1080p.mkv", "Cidade de Deus (2002).mkv", true)] // a pasta já está no padrão
    [InlineData("Mr. & Mrs. Smith 2005", "Mr.and.Mrs.Smith.2005.1080p.mkv", "Mr. & Mrs. Smith (2005).mkv", false)]
    public async Task MovieFolderWithAnotherTitleNeedsConfirmation(string folder, string file, string expected, bool needsConfirmation)
    {
        _library.File($"{folder}/{file}");

        Assert.Equal((expected, needsConfirmation), (await OfflineItemsAsync(MediaKind.Movie))[file]);
    }

    [Fact]
    public void NamesThatDifferOnlyInCaseAreAConflict()
    {
        // Só existem juntos em discos que diferenciam maiúsculas (Linux), por isso a pasta é montada à mão.
        var path = Path.Combine(_library.Root, "Dark");
        string[] videos = [Path.Combine(path, "dark.s01e01.mkv"), Path.Combine(path, "Dark.S01E01.mkv")];

        var plan = FileNamePlanner.Plan(new LibraryFolder(MediaKind.Series, _library.Root, path, "Dark", false, videos, [], [], []), renameSubtitles: true);

        Assert.Equal(FolderStatus.NeedsReview, plan.Status);
        Assert.All(plan.Items, i => Assert.Equal(ItemStatus.Conflict, i.Status));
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
