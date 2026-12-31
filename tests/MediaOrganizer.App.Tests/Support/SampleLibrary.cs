using System.Text;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.State;
using MediaOrganizer.Core.Subtitles;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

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
            .ShowWithSeasons(70523, "Dark", "de", Art(app, "dark", 200), 1, 2)
            .SeasonWithDates(70523, 1, "de", Episodes("Geheimnisse", "Lügen", "Gestern und Heute", "Doppelleben", "Wahrheiten"))
            .SeasonWithDates(70523, 2, "de", Episodes("Anfänge und Enden", "Dunkle Materie", "Gespenster"))
            .Search("Chernobyl", "en-US", (87108, "Chernobyl", "Chernobyl", "en"))
            .ShowWithSeasons(87108, "Chernobyl", "en", Art(app, "chernobyl", 80), 1)
            .SeasonWithDates(87108, 1, "en-US", Episodes("1:23:45", "Please Remain Calm"))
            .Search("Severance", "en-US", (95396, "Severance", "Severance", "en"))
            .ShowWithSeasons(95396, "Severance", "en", Art(app, "severance", 330), 1)
            .SeasonWithDates(95396, 1, "en-US", Episodes("Good News About Hell", "Half Loop", "In Perpetuity"));
    }

    /// <summary>A Coleção já verificada, com muitas séries: "Falta 01…" incompletas e "Tudo 01…" completas.</summary>
    public static async Task<AppHarness> OpenCollectionAsync(int incomplete, int complete, int width = 1280, int height = 820, AppTheme theme = AppTheme.Light,
        Action<AppHarness>? arrange = null)
    {
        var app = new AppHarness(a =>
        {
            ArrangeSeries(a, incomplete, complete);
            arrange?.Invoke(a);
        }, width, height, theme);
        app.Go(Page.Collection);
        await app.Get<CollectionViewModel>().AnalyzeCommand.ExecuteAsync(null);
        AppHarness.Pump();
        return app;
    }

    public static void ArrangeSeries(AppHarness app, int incomplete, int complete)
    {
        for (var i = 0; i < 8; i++) Art(app, $"capa{i}", i * 45);
        for (var i = 1; i <= incomplete + complete; i++)
        {
            var name = i <= incomplete ? $"Falta {i:00}" : $"Tudo {i - incomplete:00}";
            app.Library.File($"{name}/{name} S01E01.mkv");
            app.Tmdb.Search(name, "en-US", (1000 + i, name, name, "en"))
                .ShowWithSeasons(1000 + i, name, "en", new MediaArt($"/capa{i % 8}.png", $"/capa{i % 8}-fundo.png"), 1)
                .SeasonWithDates(1000 + i, 1, "en-US", i <= incomplete ? Episodes("Um", "Dois", "Três") : Episodes("Um"));
        }
    }

    /// <summary>Legendas com faltantes (Dark), completa (Chernobyl), nada encontrado (Severance) e sem correspondência.</summary>
    public static async Task<AppHarness> OpenSubtitlesAsync(FakeSubtitleProvider site, int width = 1280, int height = 820, AppTheme theme = AppTheme.Light,
        Action<AppHarness>? arrange = null, Action<AppSettings>? settings = null, Action<IServiceCollection>? services = null)
    {
        var app = new AppHarness(a =>
        {
            ArrangeSubtitles(a, site);
            arrange?.Invoke(a);
        }, width, height, theme, settings, s =>
        {
            s.AddSingleton(new SubtitleProviderSet([site], TimeProvider.System));
            services?.Invoke(s);
        });
        app.Go(Page.Subtitles);
        await app.Get<SubtitlesViewModel>().AnalyzeCommand.ExecuteAsync(null);
        AppHarness.Pump();
        return app;
    }

    public static void ArrangeSubtitles(AppHarness app, FakeSubtitleProvider site)
    {
        Arrange(app);
        foreach (var video in Directory.GetFiles(Path.Combine(app.Library.Root, "Dark"), "*.mkv", SearchOption.AllDirectories)) new MkvBuilder().Video().WriteTo(video);
        var episode = SyntheticSubtitles.Episode(seed: 1);
        Subtitle(app, "Dark/Season 1/Dark.S01E01.1080p.WEB.x264-GRUPO.en.srt", episode);
        foreach (var name in new[] { "Chernobyl S01E01 - 1 23 45", "Chernobyl S01E02 - Please Remain Calm" })
        {
            Subtitle(app, $"Chernobyl/{name}.pt-BR.srt", episode);
            Subtitle(app, $"Chernobyl/{name}.en.srt", episode);
        }

        // Do episódio 1 de Dark, em ordem: outra versão, atrasada 2,5 s e sincronizada.
        site.Has(1, "pt-BR", release: "Dark.S01E01.720p.BluRay.x264-OUTRO").Has(1, "pt-BR", release: "Dark.S01E01.1080p.WEB.H264-ATRASADA")
            .Has(1, "pt-BR", release: "Dark.S01E01.1080p.WEB.x264-GRUPO")
            .Has(2, "pt-BR", hash: true, release: "Dark.S01E02.1080p.WEB.x264-GRUPO").Has(2, "en", release: "Dark.S01E02.WEB-DL");
        site.Knows = q => q.VideoPath.Contains("Dark", StringComparison.Ordinal);
        site.ContentFor = c => Encoding.UTF8.GetBytes(SyntheticSubtitles.ToSrt(
            c.ReleaseName!.EndsWith("OUTRO", StringComparison.Ordinal) ? SyntheticSubtitles.Episode(seed: 9)
            : c.ReleaseName.EndsWith("ATRASADA", StringComparison.Ordinal) ? SyntheticSubtitles.Shift(episode, 2.5)
            : SyntheticSubtitles.Translation(episode, seed: 5)));
    }

    private static void Subtitle(AppHarness app, string path, IEnumerable<SubtitleCue> cues) =>
        File.WriteAllText(app.Library.File(path), SyntheticSubtitles.ToSrt(cues));

    private static MediaArt Art(AppHarness app, string name, float hue)
    {
        app.Net.Images[$"w154/{name}.png"] = Draw(154, 231, hue);
        app.Net.Images[$"w342/{name}.png"] = Draw(342, 513, hue);
        app.Net.Images[$"w1280/{name}-fundo.png"] = Draw(1280, 720, hue);
        return new MediaArt($"/{name}.png", $"/{name}-fundo.png");
    }

    /// <summary>Uma "foto" com claro, escuro e formas grandes, para julgar o véu e o desfoque.</summary>
    internal static byte[] Draw(int width, int height, float hue)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        using var sky = SKShader.CreateLinearGradient(default, new SKPoint(width, height), [SKColor.FromHsl(hue, 60, 75), SKColor.FromHsl(hue + 40, 70, 15)], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { IsAntialias = true, Shader = sky };
        canvas.DrawRect(0, 0, width, height, paint);
        paint.Shader = null;
        paint.Color = SKColor.FromHsl(hue + 20, 90, 92);
        canvas.DrawCircle(width * 0.72f, height * 0.3f, height * 0.16f, paint);
        for (var i = 0; i < 7; i++)
        {
            paint.Color = SKColor.FromHsl(hue + i * 9, 45, 12 + i * 4);
            canvas.DrawRect(width * i / 7f, height * (0.45f + 0.07f * (i * 3 % 5)), width / 6f, height, paint);
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static (int, string, string?)[] Episodes(params string[] names) =>
        [.. names.Select((name, index) => (index + 1, name, (string?)$"2019-05-{index + 1:00}"))];
}
