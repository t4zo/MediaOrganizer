using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.App.Views;
using MediaOrganizer.Core.State;
using MediaOrganizer.Core.Subtitles;
using Microsoft.Extensions.DependencyInjection;
using Page = MediaOrganizer.App.Services.Page;

namespace MediaOrganizer.App.Tests;

public sealed class SubtitlesViewTests
{
    [Fact]
    public Task AllCommandsAreReachable() => Ui.Run(async () =>
    {
        var site = new FakeSubtitleProvider("OpenSubtitles");
        using var app = new AppHarness(a => SampleLibrary.ArrangeSubtitles(a, site), services: s => s.AddSingleton(new SubtitleProviderSet([site], TimeProvider.System)));
        app.Go(Page.Subtitles);
        var subtitles = app.Get<SubtitlesViewModel>();
        app.Get<SubtitleProviderSet>().Report(new SubtitleProviderException("OpenSubtitles", SubtitleProviderError.QuotaExceeded, "Cota do OpenSubtitles esgotada."));
        var seen = new HashSet<ICommand>();
        void Look()
        {
            AppHarness.Pump();
            seen.UnionWith(ViewChecks.Commands(View(app)));
        }

        Look();
        app.Net.HoldTmdb = new TaskCompletionSource();
        var analysis = subtitles.AnalyzeCommand.ExecuteAsync(null);
        Look();
        app.Net.HoldTmdb.SetResult();
        app.Net.HoldTmdb = null;
        await analysis;
        Look();
        Assert.Contains(Texts(app), t => t.Text == "Cota do OpenSubtitles esgotada.");

        app.Get<SubtitleProviderSet>().ResetDisabled();
        await subtitles.AnalyzeCommand.ExecuteAsync(null);
        foreach (var folder in subtitles.Folders.ToList())
        {
            subtitles.SelectedFolder = folder;
            Look();
        }
        var folders = subtitles.Folders.ToList();
        var video = (subtitles.SelectedFolder = Folder(app, "Dark")).Videos[0];
        site.HoldDownloads = new TaskCompletionSource();
        var check = video.VerifySyncCommand.ExecuteAsync(null);
        await AppHarness.WaitAsync(() => site.Downloads.Count > 0);
        Look();
        site.HoldDownloads.SetResult();
        await check;

        Assert.Empty(new (string Name, ICommand Command)[]
        {
            ("ChooseFolder", subtitles.ChooseFolderCommand), ("Analyze", subtitles.AnalyzeCommand), ("AnalyzeCancel", subtitles.AnalyzeCancelCommand),
            ("RefreshAll", subtitles.RefreshAllCommand), ("DownloadSelected", subtitles.DownloadSelectedCommand), ("OpenSettings", subtitles.OpenSettingsCommand),
            ("VerifySync", video.VerifySyncCommand), ("VerifySyncCancel", video.VerifySyncCancelCommand),
        }.Where(c => !seen.Contains(c.Command)).Select(c => c.Name));
        foreach (var (name, command) in new (string, Func<SubtitleFolderViewModel, ICommand>)[]
        {
            ("Identify", f => f.IdentifyCommand), ("EmbedExisting", f => f.EmbedExistingCommand), ("Refresh", f => f.RefreshCommand),
            ("Download", f => f.DownloadCommand), ("SelectAll", f => f.SelectAllCommand),
        })
            Assert.True(folders.Any(f => seen.Contains(command(f))), name);
    });

    [Fact]
    public Task SelectionChangesArt() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles"));
        var subtitles = app.Get<SubtitlesViewModel>();
        Assert.Equal(ArtLayout.Header, subtitles.Art.Layout);
        Assert.Same(subtitles.Art, app.Shell.PageArt);

        subtitles.SelectedFolder = Folder(app, "Dark");
        await AppHarness.WaitAsync(() => subtitles.Art.Backdrop is not null && app.Net.ImageRequests.Contains("w1280/dark-fundo.png"));
        var dark = subtitles.Art.Backdrop;
        var changes = 0;
        subtitles.Art.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(PageArt.Backdrop) ? 1 : 0;
        subtitles.SearchText = "dar"; // filtrar mantém a pasta e não pisca a arte
        AppHarness.Pump();
        Assert.Equal(0, changes);

        subtitles.SearchText = "";
        subtitles.SelectedFolder = Folder(app, "Severance");
        await AppHarness.WaitAsync(() => subtitles.Art.Backdrop is { } art && art != dark);
        subtitles.SelectedFolder = Folder(app, "Pasta desconhecida");
        await AppHarness.WaitAsync(() => subtitles.Art.Backdrop is null);
    });

    [Theory]
    [InlineData(AppTheme.Light)]
    [InlineData(AppTheme.Dark)]
    public Task WhiteArtIsReadable(AppTheme theme) => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles"), theme: theme, arrange: a =>
        {
            foreach (var key in a.Net.Images.Keys.Where(k => k.StartsWith("w1280", StringComparison.Ordinal)).ToList())
                a.Net.Images[key] = AppHarness.SolidImage(1280, 720, Colors.White);
        });
        var subtitles = app.Get<SubtitlesViewModel>();
        subtitles.SelectedFolder = Folder(app, "Dark");
        await AppHarness.WaitAsync(() => subtitles.Art.Backdrop is not null);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        AppHarness.Pump();

        var texts = Texts(app).Where(t => t.Text is { Length: > 0 } && Place(t, app).Bottom < 268).ToList();
        Assert.Contains(texts, t => t.Text == "Dark");
        Assert.Contains(texts, t => t.Text == "Pasta: Dark · 3 de 5 encontradas");
        Assert.Empty(ViewChecks.Unreadable(app.Window, texts));
    });

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task LastRowIsAboveTheBottomBar(int width, int height) => Ui.Run(async () =>
    {
        var site = new FakeSubtitleProvider("OpenSubtitles") { RemainingDownloads = 18 };
        using var app = await SampleLibrary.OpenSubtitlesAsync(site, width, height, arrange: a =>
        {
            for (var i = 1; i <= 25; i++) a.Library.File($"Longa/Longa.S01E{i:00}.mkv");
            a.Tmdb.Search("Longa", "en-US", (5, "Longa", "Longa", "pt")).ShowWithSeasons(5, "Longa", "pt", 1);
        });
        app.Get<SubtitlesViewModel>().SelectedFolder = Folder(app, "Longa");
        AppHarness.Pump();
        var bar = BottomBar(app);
        var texts = bar.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).ToList();
        Assert.Contains(texts, t => t.Text == "OpenSubtitles: 18 download(s) restante(s) hoje");
        Assert.Contains(texts, t => t.Text == app.Get<SubtitlesViewModel>().OutputHint);
        Assert.All(texts, t =>
        {
            Assert.DoesNotContain(t.TextLayout.TextLines, l => l.HasCollapsed);
            Assert.True(Place(bar, app).Contains(Place(t, app)), $"{t.Text}: {Place(t, app)} fora de {Place(bar, app)}");
        });

        var scroll = ((Control)MediaPage(app).Body!).GetVisualDescendants().OfType<ScrollViewer>().First(s => s.IsEffectivelyVisible);
        scroll.ScrollToEnd();
        AppHarness.Pump();
        AppHarness.Pump();

        Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
        var last = Texts(app).Where(t => t.Text == "Nenhuma encontrada").Max(t => Place(t, app).Bottom);
        Assert.InRange(Place(bar, app).Top - last, 0, 60);
    });

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task IconButtonsHaveNamesAndNothingGoesUnderTheMenu(int width, int height) => Ui.Run(async () =>
    {
        var site = new FakeSubtitleProvider("OpenSubtitles");
        using var app = await SampleLibrary.OpenSubtitlesAsync(site, width, height);
        await Folder(app, "Dark").Videos[0].VerifySyncCommand.ExecuteAsync(null);
        Assert.NotNull(Folder(app, "Dark").Videos[0].SyncSummary);

        foreach (var folder in app.Get<SubtitlesViewModel>().Folders.ToList())
        {
            app.Get<SubtitlesViewModel>().SelectedFolder = folder;
            AppHarness.Pump();
            Assert.Empty(ViewChecks.IconButtonsWithoutName(View(app)));
            Assert.Empty(ViewChecks.Inside(new Rect(0, 0, 232, height), app.Window.FindControl<ContentControl>("PageHost")!));
            Assert.All(Texts(app).Where(t => t.Text is { Length: > 0 } && t.FindAncestorOfType<ScrollViewer>() is null), t => Assert.InRange(Place(t, app).Right, 232, width - 24));
        }
    });

    [Fact]
    public Task SyncResultIsShownInTheRow() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles"));
        var dark = app.Get<SubtitlesViewModel>().SelectedFolder = Folder(app, "Dark");
        AppHarness.Pump();
        Assert.Contains(Texts(app), t => t.Text == "hash" && t.Classes.Contains("done"));

        await dark.Videos[0].VerifySyncCommand.ExecuteAsync(null);
        var item = dark.Videos[0].Items.Single();
        AppHarness.Pump();
        Assert.True(item.SyncGood);
        Assert.Contains(Texts(app), t => t.Text == item.SyncText && t.Classes.Contains("done"));
        Assert.Contains(Texts(app), t => t.Text == dark.Videos[0].SyncSummary);

        item.SelectedOption = item.Options.Single(o => o.Candidate.ReleaseName!.EndsWith("ATRASADA", StringComparison.Ordinal));
        AppHarness.Pump();
        Assert.Contains(Texts(app), t => t.Text == item.SyncText && t.Classes.Contains("review"));
        Assert.True(Assert.Single(View(app).GetVisualDescendants().OfType<CheckBox>(), c => c.IsEffectivelyVisible && c.Content as string == item.FixSyncText).IsChecked);
    });

    [Fact]
    public Task ChoicesSurviveChangingTheFolder() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles"));
        var subtitles = app.Get<SubtitlesViewModel>();
        var dark = subtitles.SelectedFolder = Folder(app, "Dark");
        AppHarness.Pump();
        var item = dark.Videos[0].Items.Single();
        var chosen = item.SelectedOption = item.Options[^1];
        dark.Videos[1].Items[1].IsSelected = false;
        Assert.Equal(2, subtitles.SelectedCount);

        foreach (var name in new[] { "Severance", "Chernobyl", "Dark" })
        {
            subtitles.SelectedFolder = Folder(app, name);
            AppHarness.Pump();
        }
        app.Go(Page.History);
        app.Go(Page.Subtitles);

        Assert.Same(chosen, item.SelectedOption);
        Assert.Equal(2, subtitles.SelectedCount);
        Assert.Contains(Texts(app), t => t.Text == "2 legenda(s) selecionada(s) em 1 pasta(s)");
    });

    [Fact]
    public Task OneMissingSubtitleIsSingular() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles"), arrange: a => a.Library.File("Severance/Severance.S01E01.en.srt"));
        var folders = app.Get<SubtitlesViewModel>().Folders;

        Assert.Equal("Falta 1\u00A0pt-BR", folders.Single(f => f.FolderName == "Severance").StatusText);
        Assert.StartsWith("Faltam ", folders.Single(f => f.FolderName == "Dark").StatusText, StringComparison.Ordinal);
    });

    [Fact]
    public Task SelectAllSwitchesToUnselectAll() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles"));
        var dark = app.Get<SubtitlesViewModel>().SelectedFolder = Folder(app, "Dark");
        AppHarness.Pump();
        Assert.Equal(3, dark.SelectedCount);

        Click(app, Button(app, "Desmarcar todas"));
        Assert.Equal(0, dark.SelectedCount);
        Assert.False(Button(app, "Baixar faltantes (0)").IsEffectivelyEnabled);
        Click(app, Button(app, "Selecionar todas"));
        Assert.Equal(3, dark.SelectedCount);
        Assert.True(Button(app, "Baixar faltantes (3)").IsEffectivelyEnabled);
    });

    [Fact]
    public Task DownloadShowsBothProgressesAboveTheList() => Ui.Run(async () =>
    {
        var site = new FakeSubtitleProvider("OpenSubtitles");
        var merge = new HeldMerge();
        using var app = await SampleLibrary.OpenSubtitlesAsync(site, settings: s =>
        {
            s.SubtitleOutput = SubtitleOutput.Embed;
            s.MkvMergePath = Path.GetTempFileName();
        }, services: s => s.AddSingleton<IMkvMergeRunner>(merge));
        var subtitles = app.Get<SubtitlesViewModel>();

        var download = subtitles.DownloadSelectedCommand.ExecuteAsync(null);
        await AppHarness.WaitAsync(() => subtitles.HasCurrentProgress);

        var list = Place((Control)MediaPage(app).List!, app);
        foreach (var text in new[] { subtitles.ProgressText, subtitles.CurrentProgressText! })
            Assert.True(list.Contains(Place(Assert.Single(Texts(app), t => t.Text == text), app)), text);
        Assert.Equal(2, View(app).GetVisualDescendants().OfType<ProgressBar>().Count(p => p.IsEffectivelyVisible && !p.IsIndeterminate && list.Contains(Place(p, app))));

        merge.Hold.SetResult();
        await download;
        File.Delete(app.Get<SettingsStore>().Current.MkvMergePath!);
    });

    [Fact]
    public Task ProgressIsShownWhileSearching() => Ui.Run(async () =>
    {
        var site = new FakeSubtitleProvider("OpenSubtitles");
        using var app = await SampleLibrary.OpenSubtitlesAsync(site);
        var subtitles = app.Get<SubtitlesViewModel>();
        app.Net.HoldTmdb = new TaskCompletionSource();
        app.Library.File("Nova/Nova.S01E01.mkv"); // as outras já estão no cache
        var analysis = subtitles.AnalyzeCommand.ExecuteAsync(null);
        await AppHarness.WaitAsync(() => subtitles.Progress > 0);

        Assert.Contains(Texts(app), t => t.Text == subtitles.ProgressText);
        Assert.Contains(View(app).GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.Content as string == "Cancelar");

        subtitles.AnalyzeCancelCommand.Execute(null);
        app.Net.HoldTmdb.SetResult();
        await analysis;
    });

    [Fact]
    public Task F5WhileSearchingAgainDoesNotStartAnotherSearch() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles"));
        var subtitles = app.Get<SubtitlesViewModel>();
        var names = subtitles.Folders.Select(f => f.FolderName).ToList();
        app.Net.HoldTmdb = new TaskCompletionSource();
        app.Library.File("Nova/Nova.S01E01.mkv"); // as outras já estão no cache
        var search = subtitles.RefreshAllCommand.ExecuteAsync(null);
        await AppHarness.WaitAsync(() => subtitles.Progress > 0);

        app.Window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        AppHarness.Pump();
        app.Net.HoldTmdb.SetResult();
        await search;
        await AppHarness.WaitAsync(() => !subtitles.IsAnalyzing);

        Assert.Equal([.. names.Append("Nova").Order()], subtitles.Folders.Select(f => f.FolderName).Order());
        Assert.True(subtitles.AnalyzeCommand.CanExecute(null));
        Assert.True(subtitles.RefreshAllCommand.CanExecute(null));
    });

    [Fact]
    public Task CancelStopsSearchingEverythingAgain() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles"));
        var subtitles = app.Get<SubtitlesViewModel>();
        app.Net.HoldTmdb = new TaskCompletionSource(); // nunca responde: só o Cancelar termina
        app.Library.File("Nova/Nova.S01E01.mkv"); // as outras já estão no cache
        var search = subtitles.RefreshAllCommand.ExecuteAsync(null);
        await AppHarness.WaitAsync(() => subtitles.Progress > 0);

        subtitles.AnalyzeCancelCommand.Execute(null);
        await search.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.False(subtitles.IsAnalyzing);
        Assert.Equal("Busca cancelada.", app.Get<Services.ShellServices>().Toast?.Message);
        Assert.True(subtitles.RefreshAllCommand.CanExecute(null));
    });

    /// <summary>mkvmerge que anuncia 63% e para, até ser liberado (e então falha, sem mexer nos vídeos).</summary>
    private sealed class HeldMerge : IMkvMergeRunner
    {
        public TaskCompletionSource Hold { get; } = new();

        public async Task<MkvMergeResult> RunAsync(string executable, IReadOnlyList<string> arguments, IProgress<double>? progress, CancellationToken ct)
        {
            progress?.Report(0.63);
            await Hold.Task.WaitAsync(ct);
            return new MkvMergeResult(2, ["#GUI#error Interrompido."]);
        }
    }

    private static SubtitleFolderViewModel Folder(AppHarness app, string name) => app.Get<SubtitlesViewModel>().Folders.Single(f => f.FolderName == name);

    private static SubtitlesView View(AppHarness app) => app.Window.GetVisualDescendants().OfType<SubtitlesView>().Single();

    private static MediaPage MediaPage(AppHarness app) => View(app).GetVisualDescendants().OfType<MediaPage>().Single();

    private static GlassPanel BottomBar(AppHarness app) => MediaPage(app).GetVisualDescendants().OfType<GlassPanel>().Single(g => g.Kind == GlassKind.BottomBar);

    private static List<TextBlock> Texts(AppHarness app) => [.. View(app).GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible)];

    private static Button Button(AppHarness app, string text) =>
        View(app).GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text));

    private static Rect Place(Visual visual, AppHarness app) => new(visual.TranslatePoint(default, app.Window)!.Value, visual.Bounds.Size);

    private static void Click(AppHarness app, Control control)
    {
        var point = Place(control, app).Center;
        app.Window.MouseDown(point, MouseButton.Left);
        app.Window.MouseUp(point, MouseButton.Left);
        AppHarness.Pump();
    }
}
