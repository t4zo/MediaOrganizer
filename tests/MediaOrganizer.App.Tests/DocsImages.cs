using System.Globalization;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.Core;
using MediaOrganizer.Core.Execution;
using MediaOrganizer.Core.State;
using MediaOrganizer.Core.Tests;
using Microsoft.Extensions.DependencyInjection;
using Page = MediaOrganizer.App.Services.Page;

namespace MediaOrganizer.App.Tests;

/// <summary>
/// Recria as imagens de <c>docs/images/</c>, com uma biblioteca de exemplo e capas desenhadas por código.
/// Só roda com a variável de ambiente <c>DOCS_IMAGES=1</c>.
/// </summary>
public sealed class DocsImages
{
    /// <summary>Um caminho curto e fixo, porque ele aparece nas imagens.</summary>
    private static readonly string Library = Path.GetFullPath("/tmp/Series");

    [Fact]
    public Task Create()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("DOCS_IMAGES") == "1", "Só recria as imagens da documentação com DOCS_IMAGES=1.");
        Assert.False(Directory.Exists(Library), $"{Library} já existe. As imagens usam essa pasta e a apagam no fim: tire-a do lugar antes.");
        return Ui.Run(async () =>
        {
            var culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
                await OrganizeAsync();
                Directory.Delete(Library, recursive: true);
                await CollectionAsync();
                Onboarding();
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
                if (Directory.Exists(Library)) Directory.Delete(Library, recursive: true);
            }
        });
    }

    private static async Task OrganizeAsync()
    {
        using var app = Open(a =>
        {
            Show(a, 60059, "Better Call Saul", "en", 2015, 40, DrawnArt.Scene.Desert, [["Uno", "Mijo", "Nacho"]]);
            Show(a, 87108, "Chernobyl", "en", 2019, 85, DrawnArt.Scene.City, [["1:23:45", "Please Remain Calm"]]);
            Show(a, 70523, "Dark", "de", 2017, 205, DrawnArt.Scene.Forest, [["Geheimnisse", "Lügen", "Gestern und Heute"]]);
            Show(a, 3001, "Mystery Science", "en", 2017, 290, DrawnArt.Scene.Hills, [["Pilot"]], folder: "Mystery Show");
            Show(a, 93405, "Squid Game", "ko", 2021, 335, DrawnArt.Scene.Sea, [["Red Light, Green Light", "Hell"]], folder: "Round 6", inPortuguese: "Round 6");
        },
        "Better Call Saul/Better.Call.Saul.S01E01.1080p.BluRay.x265-RARBG.mp4", "Better Call Saul/Better.Call.Saul.S01E02.1080p.BluRay.x265-RARBG.mp4",
        "Chernobyl/Chernobyl.S01E01.720p.mkv", "Chernobyl/Chernobyl.S01E01.1080p.mkv",
        "Dark/Dark.S01E01.1080p.WEB.x265-GRP.mkv", "Dark/Dark.S01E01.1080p.WEB.x265-GRP.en.srt", "Dark/Dark S01E02 - Lies.mkv", "Dark/Dark S01E03.mp4", "Dark/RARBG.txt",
        "Mystery Show/Mystery.Show.S01E01.mkv", "Round 6/Round.6.S01E01.mkv");

        var shell = app.Get<ShellServices>();
        var organize = app.Get<OrganizeViewModel>();
        await organize.AnalyzeCommand.ExecuteAsync(null);
        Select(organize, "Dark");
        await SaveAsync(app, "preview-light");
        AppThemes.Apply(AppTheme.Dark);
        await SaveAsync(app, "preview-dark");
        AppThemes.Apply(AppTheme.Light);

        Select(organize, "Mystery Show");
        await SaveAsync(app, "review");
        var choosing = organize.SelectedFolder!.ChangeMatchCommand.ExecuteAsync(null);
        await AppHarness.WaitAsync(() => shell.Dialog is MatchDialogViewModel { Results.Count: > 0 });
        await SaveAsync(app, "match-dialog");
        shell.Dialog!.Cancel();
        await choosing;

        var applying = organize.ApplyCommand.ExecuteAsync(null);
        ((ConfirmDialogViewModel)shell.Dialog!).ConfirmCommand.Execute(null);
        await applying;
        Select(organize, "Dark");
        await SaveAsync(app, "nothing-changed");

        SaveHistory(app);
        shell.Toast?.DismissCommand.Execute(null);
        app.Go(Page.Organize);
        app.Go(Page.History);
        await SaveAsync(app, "history");
    }

    private static async Task CollectionAsync()
    {
        using var app = Open(a =>
        {
            Show(a, 83867, "Andor", "en", 2022, 20, DrawnArt.Scene.Hills, [["Kassa", "That Would Be Me", "Reckoning"]], upcoming: [("Aldhani", "2026-01-03")]);
            Show(a, 94605, "Arcane", "en", 2021, 265, DrawnArt.Scene.City, [["Welcome to the Playground", "Some Mysteries Are Better Left Unsolved"]]);
            Show(a, 4613, "Band of Brothers", "en", 2001, 95, DrawnArt.Scene.Forest, [["Currahee", "Day of Days", "Carentan"]]);
            Show(a, 60059, "Better Call Saul", "en", 2015, 40, DrawnArt.Scene.Desert, [["Uno", "Mijo", "Nacho"]]);
            Show(a, 87108, "Chernobyl", "en", 2019, 85, DrawnArt.Scene.City, [["1:23:45", "Please Remain Calm"]]);
            Show(a, 70523, "Dark", "de", 2017, 205, DrawnArt.Scene.Forest,
                [["Geheimnisse", "Lügen", "Gestern und Heute", "Doppelleben", "Wahrheiten", "Sic Mundus Creatus Est", "Kreuzwege", "Was man sät, das wird man ernten", "Alles ist jetzt", "Alpha und Omega"],
                ["Anfänge und Enden", "Dunkle Materie", "Gespenster", "Die Reisenden"], ["Deja-vu", "Die Überlebenden"]]);
            Show(a, 60622, "Fargo", "en", 2014, 215, DrawnArt.Scene.Hills, [["The Crocodile's Dilemma", "The Rooster Prince"]]);
            Show(a, 95396, "Severance", "en", 2022, 180, DrawnArt.Scene.Sea, [["Good News About Hell", "Half Loop"]], upcoming: [("In Perpetuity", "2026-01-05")]);
            Show(a, 126308, "Shogun", "en", 2024, 5, DrawnArt.Scene.Sea, [["Anjin", "Servants of Two Masters"]], upcoming: [("Tomorrow is Tomorrow", "2026-01-13"), ("The Eightfold Fence", "2026-01-13")]);
            Show(a, 93405, "Squid Game", "ko", 2021, 335, DrawnArt.Scene.City, [["Red Light, Green Light", "Hell"]], folder: "Round 6", inPortuguese: "Round 6");
            Show(a, 63639, "The Expanse", "en", 2015, 235, DrawnArt.Scene.Desert, [["Dulcinea", "The Big Empty", "Remember the Cant"]]);
        },
        "Andor/Andor S01E01 - Kassa.mkv", "Arcane/Arcane S01E01 - Welcome to the Playground.mkv", "Arcane/Arcane S01E02 - Some Mysteries Are Better Left Unsolved.mkv",
        "Band of Brothers/Band of Brothers S01E01 - Currahee.mkv", "Band of Brothers/Band of Brothers S01E02 - Day of Days.mkv",
        "Better Call Saul/Better Call Saul S01E01 - Uno.mp4", "Better Call Saul/Better Call Saul S01E02 - Mijo.mp4", "Better Call Saul/Better Call Saul S01E03 - Nacho.mp4",
        "Chernobyl/Chernobyl S01E01 - 1.23.45.mkv", "Chernobyl/Chernobyl S01E02 - Please Remain Calm.mkv",
        "Dark/Dark S01E01 - Geheimnisse.mkv", "Dark/Dark S01E02 - Lügen.mkv", "Dark/Dark S01E03 - Gestern und Heute.mkv", "Dark/Dark S01E05 - Wahrheiten.mkv",
        "Dark/Dark S01E06 - Sic Mundus Creatus Est.mkv", "Dark/Dark S01E07 - Kreuzwege.mkv", "Dark/Dark S01E10 - Alpha und Omega.mkv", "Dark/Dark S02E01 - Anfänge und Enden.mkv",
        "Fargo/Fargo S01E01 - The Crocodile's Dilemma.mkv", "Fargo/Fargo S01E02 - The Rooster Prince.mkv",
        "Severance/Severance S01E01 - Good News About Hell.mkv", "Severance/Severance S01E02 - Half Loop.mkv",
        "Shogun/Shogun S01E01 - Anjin.mkv", "Shogun/Shogun S01E02 - Servants of Two Masters.mkv",
        "Round 6/Squid Game S01E01 - Red Light, Green Light.mkv", "Round 6/Squid Game S01E02 - Hell.mkv",
        "The Expanse/The Expanse S01E01 - Dulcinea.mkv");

        app.Go(Page.Collection);
        var collection = app.Get<CollectionViewModel>();
        await collection.AnalyzeCommand.ExecuteAsync(null);
        await SaveAsync(app, "collection");
        collection.OpenCommand.Execute(collection.Series.Single(s => s.FolderName == "Dark"));
        await SaveAsync(app, "series");
        app.Go(Page.Settings);
        await SaveAsync(app, "settings");
    }

    private static void Onboarding()
    {
        Directory.CreateDirectory(Library);
        using var app = new AppHarness(settings: s => (s.TmdbApiKey, s.LastLibraryPath) = (null, Library));
        app.Save(Target("onboarding"));
    }

    private static AppHarness Open(Action<AppHarness> arrange, params string[] files)
    {
        foreach (var file in files)
        {
            var path = Path.Combine(Library, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, [0]);
        }
        // Uma sexta-feira, para os dias da prateleira de estreias serem sempre os mesmos.
        return new AppHarness(arrange, settings: s => s.LastLibraryPath = Library,
            services: s => s.AddSingleton<TimeProvider>(new Clock(new DateTimeOffset(2026, 1, 2, 12, 0, 0, TimeSpan.Zero))));
    }

    /// <param name="seasons">Os títulos dos episódios de cada temporada, a partir da primeira.</param>
    /// <param name="folder">O nome da pasta, quando é diferente do da série.</param>
    /// <param name="inPortuguese">O título no Brasil, que torna certa a correspondência com a pasta.</param>
    /// <param name="upcoming">O que ainda vai estrear na última temporada.</param>
    private static void Show(AppHarness app, int id, string name, string language, int year, float hue, DrawnArt.Scene scene, string[][] seasons, string? folder = null, string? inPortuguese = null,
        params (string Title, string Date)[] upcoming)
    {
        app.Net.Images[$"w154/{id}.png"] = DrawnArt.Draw(154, 231, hue, scene, name);
        app.Net.Images[$"w342/{id}.png"] = DrawnArt.Draw(342, 513, hue, scene, name);
        app.Net.Images[$"w1280/{id}-fundo.png"] = DrawnArt.Draw(1280, 720, hue, scene);

        var show = $$"""
            "id":{{id}},"name":"{{name}}","original_name":"{{name}}","original_language":"{{language}}","first_air_date":"{{year}}-03-01","popularity":50,
            "poster_path":"/{{id}}.png","backdrop_path":"/{{id}}-fundo.png","overview":"Uma série de exemplo, usada para criar as imagens da documentação."
            """;
        var list = string.Join(',', seasons.Select((episodes, index) => $$"""{"season_number":{{index + 1}},"episode_count":{{episodes.Length}}}"""));
        if (inPortuguese is not null) app.Tmdb.Search(inPortuguese, "pt-BR", (id, inPortuguese, name, language));
        app.Tmdb.Route($"search/tv?query={Uri.EscapeDataString(folder ?? name)}&", $$"""{"results":[{{{show}}}]}""")
            .Route($"tv/{id}?language=en-US", $$"""{{{show}},"number_of_seasons":{{seasons.Length}},"seasons":[{{list}}]}""");
        for (var season = 1; season <= seasons.Length; season++)
            app.Tmdb.SeasonWithDates(id, season, language == "de" ? "de" : "en-US",
                [.. seasons[season - 1].Select((title, index) => (title, $"{year + season - 1}-03-{index + 1:00}")).Concat(season == seasons.Length ? upcoming : [])
                    .Select((episode, index) => (index + 1, episode.Item1, (string?)episode.Item2))]);
    }

    private static void SaveHistory(AppHarness app)
    {
        void Save(int day, string description, MediaKind kind, int files, bool undone = false) => app.Get<HistoryStore>().Save(new RenameJournal
        {
            Id = $"exemplo-{day}",
            CreatedAt = new DateTimeOffset(2026, 11, day, 21, 10, 0, TimeSpan.Zero),
            LibraryPath = Library,
            Kind = kind,
            Description = description,
            UndoneAt = undone ? new DateTimeOffset(2026, 11, day, 21, 15, 0, TimeSpan.Zero) : null,
            Operations = [.. Enumerable.Range(1, files).Select(i => new JournalOperation
            {
                From = $"arquivo.{i}.mkv", To = $"Arquivo {i}.mkv", State = undone ? OperationState.Undone : OperationState.Done,
            })],
        });
        Save(28, "Andor: 12 arquivo(s)", MediaKind.Series, 12);
        Save(21, "Blade Runner 2049: 1 arquivo(s)", MediaKind.Movie, 1, undone: true);
        Save(14, "Fargo, The Expanse e mais 2 pastas", MediaKind.Series, 46);
    }

    private static void Select(OrganizeViewModel organize, string folder) => organize.SelectedFolder = organize.Folders.Single(f => f.Name == folder);

    /// <summary>Espera as capas e a troca suave do fundo antes de fotografar.</summary>
    private static async Task SaveAsync(AppHarness app, string name)
    {
        AppHarness.Pump();
        await Task.Delay(700, TestContext.Current.CancellationToken);
        app.Save(Target(name));
    }

    private static string Target(string name) => RepoRoot.Combine("docs", "images", name + ".png");
}
