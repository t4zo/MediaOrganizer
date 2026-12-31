using System.Globalization;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.App.Views;
using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.State;
using Page = MediaOrganizer.App.Services.Page;

namespace MediaOrganizer.App.Tests;

public sealed class SeriesViewTests
{
    [Fact]
    public Task OpeningShowsTheArtAndGoingBackRemovesIt() => Ui.Run(async () =>
    {
        using var app = await OpenAsync("Dark");
        var art = app.Get<CollectionViewModel>().Art;

        Assert.Equal(ArtLayout.Series, art.Layout);
        await AppHarness.WaitAsync(() => art.Backdrop is not null);
        Assert.Contains("w1280/dark-fundo.png", app.Net.ImageRequests);
        Assert.False(app.Window.GetVisualDescendants().OfType<MenuReflection>().Single().IsVisible); // cobriria a arte

        app.Get<CollectionViewModel>().BackCommand.Execute(null);
        Assert.Equal(ArtLayout.None, art.Layout);
        Assert.Null(art.Backdrop); // a próxima série não começa com a arte desta
        Assert.True(app.Window.GetVisualDescendants().OfType<MenuReflection>().Single().IsVisible);
    });

    [Fact]
    public Task ShowsTheTotalsAndTheSeason() => Ui.Run(async () =>
    {
        using var app = await OpenAsync("Dark");

        foreach (var text in new[] { "Dark", "2017, 2 temporadas, 8 episódios", "3 na pasta", "Faltam 5", "3 de 5 na pasta", "Geheimnisse",
            new DateOnly(2019, 5, 1).ToString("d", CultureInfo.CurrentCulture) })
            Assert.Contains(text, Texts(app));
        Assert.Equal(3, Texts(app).Count(t => t == "Na pasta"));
        Assert.Equal(2, Texts(app).Count(t => t == "Faltando"));

        Click(app, Tabs(app)[1]);
        Assert.Contains("0 de 3 na pasta", Texts(app));
        Assert.Contains("Gespenster", Texts(app));
        Assert.DoesNotContain("Geheimnisse", Texts(app));
    });

    [Theory]
    [InlineData(6, 1280, false)]
    [InlineData(7, 1280, true)]
    [InlineData(6, 1100, true)]
    [InlineData(4, 1100, false)]
    [InlineData(5, 980, true)]
    [InlineData(3, 980, false)]
    public Task ManySeasonsBecomeADropDown(int seasons, int width, bool dropDown) => Ui.Run(async () =>
    {
        using var app = await OpenLongAsync(seasons, width);
        var view = View(app);
        var list = Visible<ComboBox>(view).SingleOrDefault();

        Assert.Equal(dropDown, list is not null);
        Assert.Equal(dropDown ? 0 : seasons + 1, Tabs(app).Count);
        var picker = list is null ? (Control)Visible<TabStrip>(view).Single() : list;
        var summary = Visible<TextBlock>(view).Single(t => t.Text == "1 de 2 na pasta");
        Assert.True(Place(picker, app).Right + 16 < Place(summary, app).Left, $"{Place(picker, app)} e {Place(summary, app)}");

        // Os especiais vêm por último e avisam que não contam.
        var titles = (picker as SelectingItemsControl)!.Items.OfType<SeasonReportViewModel>().Select(s => s.Title).ToList();
        Assert.Equal("Especiais", titles[^1]);
        Assert.DoesNotContain(Texts(app), t => t.Contains("não contam no progresso da série", StringComparison.Ordinal));
        ((SelectingItemsControl)picker).SelectedIndex = seasons;
        AppHarness.Pump();
        Assert.Contains(Texts(app), t => t.Contains("não contam no progresso da série", StringComparison.Ordinal));
    });

    [Fact]
    public Task RefreshingKeepsTheSeasonOnScreen() => Ui.Run(async () =>
    {
        using var app = await OpenAsync("Dark");
        var series = app.Get<CollectionViewModel>().OpenSeries!;
        Click(app, Tabs(app)[1]);

        await series.RefreshCommand.ExecuteAsync(null);
        AppHarness.Pump();
        Assert.Equal("Temporada 2", series.SelectedSeason?.Title);
        Assert.True(Tabs(app)[1].IsSelected);
        Assert.Contains("Gespenster", Texts(app));

        // Ir à próxima e voltar também.
        app.Get<CollectionViewModel>().NextCommand.Execute(null);
        AppHarness.Pump();
        app.Get<CollectionViewModel>().PreviousCommand.Execute(null);
        AppHarness.Pump();
        Assert.Same(series, app.Get<CollectionViewModel>().OpenSeries);
        Assert.Equal("Temporada 2", series.SelectedSeason?.Title);
        Assert.True(Tabs(app)[1].IsSelected);
    });

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public Task RefreshingKeepsTheSeasonInTheDropDown(int chosen) => Ui.Run(async () =>
    {
        using var app = await OpenLongAsync(8, 1280);
        var series = app.Get<CollectionViewModel>().OpenSeries!;
        var list = Visible<ComboBox>(View(app)).Single();
        list.SelectedIndex = chosen;

        await series.RefreshCommand.ExecuteAsync(null);
        AppHarness.Pump();

        Assert.Equal(series.AllSeasons[chosen], series.SelectedSeason);
        Assert.Equal(chosen, list.SelectedIndex);
        Assert.Contains($"Temporada {chosen + 1}", Texts(app));
    });

    [Theory]
    [InlineData(1280)]
    [InlineData(980)]
    public Task SituationsFitTheirColumn(int width) => Ui.Run(async () =>
    {
        using var app = await OpenAsync("Datas", width, arrange: a =>
        {
            foreach (var episode in new[] { 1, 3 }) a.Library.File($"Datas/Datas S01E0{episode}.mkv");
            a.Tmdb.Search("Datas", "en-US", (6, "Datas", "Datas", "en")).ShowWithSeasons(6, "Datas", "en", 1)
                .SeasonWithDates(6, 1, "en-US", (1, "Um", "2019-05-01"), (2, "Dois", "2019-05-02"), (3, "Três", null), (4, "Quatro", null));
        });

        var situations = Visible<TextBlock>(View(app)).Where(t => t.Classes.Contains("situation")).ToList();
        Assert.Equal(["Na pasta", "Faltando", "Na pasta", "Não exibido"], situations.Select(t => t.Text));
        Assert.All(situations, t => Assert.False(t.TextLayout.TextLines[0].HasCollapsed, t.Text));
        Assert.Contains("ainda não registra", ToolTip.GetTip(situations[2].FindAncestorOfType<Grid>()!) as string);
    });

    [Fact]
    public Task WithoutAMatchShowsTheMessageInsteadOfTheTable() => Ui.Run(async () =>
    {
        using var app = await OpenAsync("Pasta desconhecida");
        var series = app.Get<CollectionViewModel>().OpenSeries!;

        Assert.Contains(series.Message!, Texts(app));
        Assert.Contains("Sem correspondência", Texts(app));
        Assert.Single(Visible<Button>(View(app)), b => b.Command == series.IdentifyCommand);
        Assert.DoesNotContain("Situação", Texts(app));
        Assert.Empty(Visible<ProgressRing>(View(app)));
        Assert.Empty(Visible<TabStrip>(View(app)));
        Assert.Empty(Visible<ComboBox>(View(app)));
    });

    [Fact]
    public Task AfterAnErrorOffersToTryAgain() => Ui.Run(async () =>
    {
        using var app = await OpenAsync("Dark");
        var series = app.Get<CollectionViewModel>().OpenSeries!;
        app.Tmdb.Offline = true;
        await series.RefreshCommand.ExecuteAsync(null);
        AppHarness.Pump();
        Assert.Contains(series.Message!, Texts(app));

        app.Tmdb.Offline = false;
        Click(app, Visible<Button>(View(app)).Single(b => b.Content as string == "Tentar de novo"));
        await AppHarness.WaitAsync(() => series.HasShow);
        AppHarness.Pump();
        Assert.Contains("Geheimnisse", Texts(app));
    });

    [Theory]
    [InlineData(AppTheme.Light, 1280)]
    [InlineData(AppTheme.Dark, 1280)]
    [InlineData(AppTheme.Light, 980)]
    [InlineData(AppTheme.Dark, 980)]
    public Task LongTitleStaysInOneReadableLineOverWhiteArt(AppTheme theme, int width) => Ui.Run(async () =>
    {
        const string name = "Aventuras Muito Longas de um Certo Grupo"; // 40 letras
        using var app = await OpenAsync("Dark", width, theme, a =>
        {
            a.Tmdb.ShowWithSeasons(70523, name, "de", new MediaArt(null, "/branca.png"), 1, 2);
            a.Net.Images["w1280/branca.png"] = AppHarness.SolidImage(1280, 720, Colors.White);
        });
        await AppHarness.WaitAsync(() => app.Get<CollectionViewModel>().Art.Backdrop is not null);
        await Task.Delay(300, TestContext.Current.CancellationToken); // a arte aparece aos poucos
        var title = Visible<TextBlock>(View(app)).Single(t => t.Text == name);

        Assert.Single(title.TextLayout.TextLines);
        // Menos de 1 px é o arredondamento do desenho da letra, que muda de um sistema para outro.
        var cut = title.TextLayout.TextLines[0].OverhangAfter;
        Assert.True(cut < 1, $"a perna do g não pode ser cortada: {cut:0.###} px para fora da linha");
        Assert.InRange(Place(Visible<TextBlock>(View(app)).Single(t => t.Text!.StartsWith("2017,", StringComparison.Ordinal)), app).Top - Place(title, app).Bottom, -12, 12);
        Assert.Equal(name, ToolTip.GetTip(title));
        Assert.Equal(width < 1100 ? 40 : 84, title.FontSize);
        var pixels = Pixels.Of(app.Window);
        var texts = Visible<TextBlock>(View(app)).Where(t => t.Text == name || t.Text!.StartsWith("2017,", StringComparison.Ordinal) || t.Text.EndsWith("na pasta", StringComparison.Ordinal)).ToList();
        Assert.Equal(4, texts.Count);
        Assert.All(texts, text =>
        {
            var (place, color) = (Place(text, app), ((ISolidColorBrush)text.Foreground!).Color);
            Assert.True(place.Right <= width - 24, $"{text.Text}: {place}");
            foreach (var x in new[] { place.Left - 2, place.Right + 1 })
                Assert.True(Wcag.Contrast(color, pixels[x, place.Center.Y]) >= Wcag.MinimumForText, $"{text.Text} em {x}: {pixels[x, place.Center.Y]}");
        });
    });

    [Fact]
    public Task F5UpdatesOnlyTheOpenSeries() => Ui.Run(async () =>
    {
        using var app = await OpenAsync("Dark");
        var collection = app.Get<CollectionViewModel>();
        app.Tmdb.Requests.Clear();

        app.Window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        await AppHarness.WaitAsync(() => app.Tmdb.Requests.Count > 0 && !collection.OpenSeries!.IsBusy);

        Assert.All(app.Tmdb.Requests, r => Assert.Contains("70523", r));
        Assert.Equal("Dark", collection.OpenSeries?.Name);
    });

    [Fact]
    public Task WalkingToAnotherSeriesStartsFromTheTop() => Ui.Run(async () =>
    {
        using var app = await OpenLongAsync(3, 980, episodes: 40);
        var scroller = Visible<ScrollViewer>(View(app)).First();
        Assert.True(scroller.IsKeyboardFocusWithin); // as teclas de rolagem valem assim que abre
        app.Window.KeyPressQwerty(PhysicalKey.PageDown, RawInputModifiers.None);
        AppHarness.Pump();
        Assert.True(scroller.Offset.Y > 200);

        app.Get<CollectionViewModel>().NextCommand.Execute(null);
        AppHarness.Pump();

        Assert.Equal(0, scroller.Offset.Y);
    });

    [Fact]
    public Task NothingGoesUnderTheMenu() => Ui.Run(async () =>
    {
        using var app = await OpenLongAsync(9, 980, episodes: 40);

        Assert.Empty(ViewChecks.Inside(new Rect(0, 0, 232, 620), app.Window.FindControl<ContentControl>("PageHost")!));
        Assert.All(Visible<GlassPanel>(View(app)), g => Assert.InRange(Place(g, app).Right, 256, 980 - 24));
    });

    [Fact]
    public Task AllCommandsAreReachable() => Ui.Run(async () =>
    {
        using var app = await OpenAsync("Dark");
        var collection = app.Get<CollectionViewModel>();
        var series = collection.OpenSeries!;

        var seen = ViewChecks.Commands(View(app));

        Assert.Empty(ViewChecks.IconButtonsWithoutName(View(app)));
        Assert.Empty(new (string Name, ICommand Command)[]
        {
            ("Back", collection.BackCommand), ("Previous", collection.PreviousCommand), ("Next", collection.NextCommand),
            ("Identify", series.IdentifyCommand), ("OpenTmdb", series.OpenTmdbCommand), ("Refresh", series.RefreshCommand),
        }.Where(c => !seen.Contains(c.Command)).Select(c => c.Name));
    });

    [Fact]
    public Task RingFillsClockwise() => Ui.Run(() =>
    {
        var ring = new ProgressRing { Value = 25, Width = 48, Height = 48, Stroke = Brushes.Red, Track = Brushes.Blue };
        var window = new Window { Width = 48, Height = 48, Background = Brushes.White, Content = ring };
        window.Show();
        // Pontos no meio do traço: em cima à direita, embaixo à direita, embaixo à esquerda, em cima à esquerda.
        var radius = 24 - ring.Thickness / 2;
        string Colors() => string.Concat(new[] { 45, 135, 225, 315 }.Select(angle =>
        {
            var pixel = Pixels.At(window, new Point(24 + radius * Math.Sin(angle * Math.PI / 180), 24 - radius * Math.Cos(angle * Math.PI / 180)));
            return pixel.R > pixel.B ? 'x' : '-';
        }));

        Assert.Equal("x---", Colors());
        ring.Value = 75;
        Assert.Equal("xxx-", Colors());
        ring.Value = 100;
        Assert.Equal("xxxx", Colors());
        ring.Value = 0;
        Assert.Equal("----", Colors());
        window.Close();
    });

    private static async Task<AppHarness> OpenAsync(string name, int width = 1280, AppTheme theme = AppTheme.Light, Action<AppHarness>? arrange = null)
    {
        var app = new AppHarness(a =>
        {
            arrange?.Invoke(a); // antes: no TMDb de teste vale a primeira resposta combinada
            SampleLibrary.Arrange(a);
        }, width, width == 980 ? 620 : 820, theme);
        app.Go(Page.Collection);
        var collection = app.Get<CollectionViewModel>();
        await collection.AnalyzeCommand.ExecuteAsync(null);
        collection.OpenCommand.Execute(collection.Series.Single(s => s.FolderName == name));
        AppHarness.Pump();
        return app;
    }

    /// <summary>Uma série com várias temporadas e especiais, um episódio de cada na pasta; e outra, pequena, depois dela.</summary>
    private static async Task<AppHarness> OpenLongAsync(int seasons, int width, int episodes = 2)
    {
        var app = await OpenAsync("Longa", width, arrange: a =>
        {
            int[] numbers = [0, .. Enumerable.Range(1, seasons)];
            a.Tmdb.Search("Longa", "en-US", (5, "Longa", "Longa", "en")).ShowWithSeasons(5, "Longa", "en", numbers);
            foreach (var season in numbers)
            {
                a.Library.File($"Longa/Longa S{season:00}E01.mkv");
                a.Tmdb.SeasonWithDates(5, season, "en-US", [.. Enumerable.Range(1, episodes).Select(e => (e, $"Episódio {e}", (string?)"2019-05-01"))]);
            }
        });
        return app;
    }

    private static SeriesView View(AppHarness app) => app.Window.GetVisualDescendants().OfType<SeriesView>().Single();

    private static IEnumerable<T> Visible<T>(Visual root) where T : Visual => root.GetVisualDescendants().OfType<T>().Where(v => v.IsEffectivelyVisible);

    private static List<TabStripItem> Tabs(AppHarness app) => [.. Visible<TabStripItem>(View(app))];

    private static List<string> Texts(AppHarness app) =>
        [.. Visible<TextBlock>(View(app)).Select(t => t.Text ?? "")];

    private static Rect Place(Visual visual, AppHarness app) => new(visual.TranslatePoint(default, app.Window)!.Value, visual.Bounds.Size);

    private static void Click(AppHarness app, Control control)
    {
        var point = Place(control, app).Center;
        app.Window.MouseMove(point);
        app.Window.MouseDown(point, MouseButton.Left);
        app.Window.MouseUp(point, MouseButton.Left);
        AppHarness.Pump();
    }
}
