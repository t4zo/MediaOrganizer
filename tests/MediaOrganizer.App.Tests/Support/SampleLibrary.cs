using MediaOrganizer.App.Services;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.Core.State;

namespace MediaOrganizer.App.Tests.Support;

/// <summary>Uma biblioteca pequena com pastas em estados diferentes, para as telas de conferência.</summary>
internal static class SampleLibrary
{
    /// <summary>O app aberto, com Organizar e Coleção já analisados.</summary>
    public static async Task<AppHarness> OpenAsync(int width = 1280, int height = 820, AppTheme theme = AppTheme.Light)
    {
        var app = new AppHarness(Arrange, width, height, theme);
        await app.Get<OrganizeViewModel>().AnalyzeCommand.ExecuteAsync(null);
        app.Go(Page.Collection);
        await app.Get<CollectionViewModel>().AnalyzeCommand.ExecuteAsync(null);
        app.Go(Page.Organize);
        return app;
    }

    public static void Arrange(AppHarness app)
    {
        foreach (var file in new[]
        {
            "Dark/Season 1/Dark.S01E01.1080p.WEB.x264-GRUPO.mkv", "Dark/Season 1/Dark.S01E02.1080p.WEB.x264-GRUPO.mkv",
            "Dark/Season 1/Dark.S01E03.1080p.WEB.x264-GRUPO.mkv", "Dark/Season 1/RARBG.txt",
            "Chernobyl/Chernobyl S01E01 - 1 23 45.mkv", "Chernobyl/Chernobyl S01E02 - Please Remain Calm.mkv",
            "Severance/Severance.S01E01.mkv", "Pasta desconhecida/arquivo S01E01.mkv",
        })
            app.Library.File(file);

        app.Tmdb.Search("Dark", "en-US", (70523, "Dark", "Dark", "de"))
            .ShowWithSeasons(70523, "Dark", "de", 1, 2)
            .SeasonWithDates(70523, 1, "de", Episodes("Geheimnisse", "Lügen", "Gestern und Heute", "Doppelleben", "Wahrheiten"))
            .SeasonWithDates(70523, 2, "de", Episodes("Anfänge und Enden", "Dunkle Materie", "Gespenster"))
            .Search("Chernobyl", "en-US", (87108, "Chernobyl", "Chernobyl", "en"))
            .ShowWithSeasons(87108, "Chernobyl", "en", 1)
            .SeasonWithDates(87108, 1, "en-US", Episodes("1:23:45", "Please Remain Calm"))
            .Search("Severance", "en-US", (95396, "Severance", "Severance", "en"))
            .ShowWithSeasons(95396, "Severance", "en", 1)
            .SeasonWithDates(95396, 1, "en-US", Episodes("Good News About Hell", "Half Loop", "In Perpetuity"));
    }

    private static (int, string, string?)[] Episodes(params string[] names) =>
        [.. names.Select((name, index) => (index + 1, name, (string?)$"2019-05-{index + 1:00}"))];
}
