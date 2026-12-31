using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.App.Views;
using MediaOrganizer.Core.State;
using Page = MediaOrganizer.App.Services.Page;

namespace MediaOrganizer.App.Tests;

public sealed class CollectionViewTests
{
    [Fact]
    public Task ShelvesStartAlignedWithTheTitleAndFadeBeforeTheMenu() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(20, 20, arrange: a => PaintCovers(a, Colors.Red));
        await AppHarness.WaitAsync(() => app.Get<CollectionViewModel>().Art.MenuPosters.Count == 2 && Posters(app).All(p => p.Source is not null));
        var menuArea = new Rect(0, 0, 232, 820);
        var pageHost = app.Window.FindControl<ContentControl>("PageHost")!;
        Assert.Equal(256, Place(Title(app, "Coleção"), app).Left);
        Assert.Equal(256, Place(Title(app, "Para completar"), app).Left);
        Assert.Equal(256, Place(Card(app, "Falta 01"), app).Left);
        Assert.Equal(256, Place(Card(app, "Tudo 01"), app).Left);
        Assert.Empty(ViewChecks.Inside(menuArea, pageHost));
        var atRest = Pixels.Of(app.Window);

        foreach (var shelf in Shelves(app)) Scroller(shelf).Offset = new Vector(600, 0);
        await AppHarness.WaitAsync(() => Posters(app).All(p => p.Source is not null));

        var scrolled = Pixels.Of(app.Window);
        Assert.Equal(atRest.Area(menuArea), scrolled.Area(menuArea));
        Assert.Empty(ViewChecks.Inside(menuArea, pageHost));
        // A capa cortada some aos poucos: junto do menu só há o fundo, e depois do esmaecer ela está inteira.
        var middle = Place(Shelves(app)[0], app).Top + 100;
        var background = ((ISolidColorBrush)app.Window.Background!).Color;
        Assert.True(Pixels.Distance(scrolled[233, middle], background) < 25);
        Assert.Equal(Colors.Red, scrolled[258, middle]);
    });

    [Fact]
    public Task ShiftWheelScrollsTheShelfAndPlainWheelThePage() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(20, 20, 980, 620);
        var (shelf, page) = (Scroller(Shelves(app)[0]), PageScroller(app));
        var point = Place(Shelves(app)[0], app).Center;

        app.Window.MouseWheel(point, new Vector(0, -1), RawInputModifiers.Shift);
        AppHarness.Pump();
        Assert.True(shelf.Offset.X > 0);
        Assert.Equal(0, page.Offset.Y);

        var before = shelf.Offset;
        app.Window.MouseWheel(point, new Vector(0, -1));
        AppHarness.Pump();
        Assert.Equal(before, shelf.Offset);
        Assert.True(page.Offset.Y > 0);
    });

    [Fact]
    public Task ArrowsWalkTheShelfAndBringTheCardIntoView() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(20, 20, 980, 620);
        Card(app, "Falta 01").Focus(NavigationMethod.Tab);

        for (var i = 0; i < 12; i++) Press(app, PhysicalKey.ArrowRight);
        Assert.Equal("Falta 13", Focused(app));
        Assert.InRange(Place(Card(app, "Falta 13"), app).Left, 256, 980 - 24 - 214);
        for (var i = 0; i < 6; i++) Press(app, PhysicalKey.ArrowLeft);
        Assert.Equal("Falta 07", Focused(app));
        Assert.InRange(Place(Card(app, "Falta 07"), app).Left, 256, 980 - 24 - 214); // nunca parado sob o esmaecer
        Assert.Null(app.Get<CollectionViewModel>().OpenSeries);

        // A segunda prateleira fica abaixo da dobra: chegar nela rola a página.
        Card(app, "Tudo 01").Focus(NavigationMethod.Tab);
        AppHarness.Pump();
        AppHarness.Pump();
        Assert.InRange(Place(Card(app, "Tudo 01"), app).Bottom, 0, 620);

        // Cada prateleira é uma parada do Tab, e lembra em que cartão estava.
        app.Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
        AppHarness.Pump();
        Assert.Equal("Falta 07", Focused(app));
        Press(app, PhysicalKey.End);
        Assert.Equal("Falta 20", Focused(app));
        Press(app, PhysicalKey.ArrowRight);
        Assert.Equal("Falta 20", Focused(app));
        Press(app, PhysicalKey.Home);
        Assert.Equal("Falta 01", Focused(app));
    });

    [Fact]
    public Task EndButtonsAppearOnlyWithThePointerAndSomethingToScroll() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(20, 2);
        var (big, small) = (Shelves(app)[0], Shelves(app)[1]);
        string[] Buttons(Shelf shelf) => [.. shelf.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).Select(b => (string)ToolTip.GetTip(b)!)];
        app.Window.MouseMove(new Point(600, 20));
        Assert.Empty(Buttons(big));

        app.Window.MouseMove(Place(big, app).Center);
        AppHarness.Pump();
        Assert.Equal(["Ver as próximas"], Buttons(big));
        Assert.Empty(ViewChecks.IconButtonsWithoutName(big));

        Click(app, big.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible));
        await AppHarness.WaitAsync(() => Scroller(big).Offset.X > 600);
        Assert.Equal(["Ver as anteriores", "Ver as próximas"], Buttons(big));
        Assert.Null(app.Get<CollectionViewModel>().OpenSeries);
        Scroller(big).Offset = new Vector(double.MaxValue, 0);
        AppHarness.Pump();
        Assert.Equal(["Ver as anteriores"], Buttons(big));

        app.Window.MouseMove(Place(small, app).Center);
        AppHarness.Pump();
        Assert.Empty(Buttons(big));
        Assert.Empty(Buttons(small));
    });

    [Theory]
    [InlineData("Enter")]
    [InlineData("Espaço")]
    [InlineData("clique")]
    public Task OpeningAndGoingBackKeepsTheScrollAndTheFocus(string how) => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(20, 20, 980, 620);
        var collection = app.Get<CollectionViewModel>();
        var (shelf, page) = (Scroller(Shelves(app)[0]), PageScroller(app));
        page.Offset = new Vector(0, 40);
        shelf.Offset = new Vector(900, 0);
        AppHarness.Pump();
        var card = Cards(app).First(c => Place(c, app).Left > 280);
        var name = ((SeriesReportViewModel)card.DataContext!).Name;

        if (how == "clique") Click(app, card);
        else
        {
            card.Focus(NavigationMethod.Tab);
            Press(app, how == "Enter" ? PhysicalKey.Enter : PhysicalKey.Space);
        }
        Assert.Equal(name, collection.OpenSeries?.Name);
        var offsets = (shelf.Offset, page.Offset);
        Assert.False(shelf.IsEffectivelyVisible);
        Press(app, PhysicalKey.Escape);

        Assert.True(shelf.IsEffectivelyVisible);
        Assert.Equal(offsets, (shelf.Offset, page.Offset));
        Assert.Equal(name, Focused(app));
    });

    [Theory]
    [InlineData(CollectionFilter.All)]
    [InlineData(CollectionFilter.Incomplete)]
    public Task GoingBackAfterVisitingAnotherPageStillFindsTheCard(CollectionFilter filter) => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(60, 1);
        var collection = app.Get<CollectionViewModel>();
        collection.FilterIndex = (int)filter;
        AppHarness.Pump();
        collection.OpenCommand.Execute(collection.Series.Single(s => s.Name == "Falta 51"));
        AppHarness.Pump();
        app.Go(Page.History);
        app.Go(Page.Collection);

        Press(app, PhysicalKey.Escape);
        await AppHarness.WaitAsync(() => Focused(app) == "Falta 51");

        var card = Place(Card(app, "Falta 51"), app);
        Assert.InRange(card.Top, 0, 820 - 200);
        Assert.InRange(card.Left, 232, 1280 - 176);
    });

    [Fact]
    public Task GoingBackFocusesTheLastSeriesSeen() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(4, 20);
        var collection = app.Get<CollectionViewModel>();
        Click(app, Card(app, "Falta 01"));
        for (var i = 0; i < 17; i++) collection.NextCommand.Execute(null);
        AppHarness.Pump();

        Press(app, PhysicalKey.Escape);
        await AppHarness.WaitAsync(() => Focused(app) == "Tudo 14");

        Assert.InRange(Place(Card(app, "Tudo 14"), app).Left, 256, 1280 - 24 - 140);
    });

    [Fact]
    public Task RightClickDoesNotOpen() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(3, 1);
        var point = Place(Card(app, "Falta 02"), app).Center;

        app.Window.MouseDown(point, MouseButton.Right);
        app.Window.MouseUp(point, MouseButton.Right);

        Assert.Null(app.Get<CollectionViewModel>().OpenSeries);
    });

    [Fact]
    public Task ClickingACardCutByTheEdgeOpensIt() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(20, 1, 1240);
        var card = Cards(app).Single(c => Place(c, app) is { Left: < 1240, Right: > 1240 });
        var point = Place(card, app).TopLeft + new Vector(10, 100);

        app.Window.MouseDown(point, MouseButton.Left);
        AppHarness.Pump();
        app.Window.MouseUp(point, MouseButton.Left);

        Assert.Same(card.DataContext, app.Get<CollectionViewModel>().OpenSeries);
        Press(app, PhysicalKey.Escape);
        Assert.Equal(0, Scroller(Shelves(app)[0]).Offset.X);
    });

    [Fact]
    public Task SearchSwitchesToAGrid() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(20, 20);
        var collection = app.Get<CollectionViewModel>();
        var search = app.Window.GetVisualDescendants().OfType<TextBox>().Single(t => t.IsEffectivelyVisible);

        search.Focus();
        app.Window.KeyTextInput("falta");
        AppHarness.Pump();
        Assert.Equal("falta", collection.SearchText);
        Assert.Empty(Shelves(app));
        var cards = Cards(app);
        Assert.Equal(20, cards.Count);
        Assert.Equal(5, cards.Count(c => Place(c, app).Top == Place(cards[0], app).Top));
        Assert.Equal(256, Place(cards[0], app).Left);

        // Setas para cima e para baixo andam uma linha.
        Card(app, "Falta 02").Focus(NavigationMethod.Tab);
        Press(app, PhysicalKey.ArrowDown);
        Assert.Equal("Falta 07", Focused(app));
        Press(app, PhysicalKey.ArrowUp);
        Assert.Equal("Falta 02", Focused(app));
        Press(app, PhysicalKey.Enter);
        Assert.Equal("Falta 02", collection.OpenSeries?.Name);
        Press(app, PhysicalKey.Escape);

        collection.SearchText = "nada disso";
        AppHarness.Pump();
        Assert.Contains(Texts(app), t => t == "Nenhuma série encontrada.");
        collection.SearchText = "";
        AppHarness.Pump();
        Assert.Equal(2, Shelves(app).Count);
    });

    [Fact]
    public Task AnotherFilterOrSearchStartsFromTheTop() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(40, 40);
        var collection = app.Get<CollectionViewModel>();
        collection.FilterIndex = (int)CollectionFilter.Incomplete;
        AppHarness.Pump();
        var grid = View(app).GetVisualDescendants().OfType<PosterList>().Single(l => l.IsEffectivelyVisible);
        var scroller = grid.GetVisualDescendants().OfType<ScrollViewer>().First();
        void Scroll()
        {
            scroller.Offset = new Vector(0, 500);
            AppHarness.Pump();
            Assert.Equal(500, scroller.Offset.Y);
        }

        Scroll();
        collection.FilterIndex = (int)CollectionFilter.Complete;
        AppHarness.Pump();
        Assert.Equal(0, scroller.Offset.Y);

        Scroll();
        collection.SearchText = "tudo";
        AppHarness.Pump();
        Assert.Equal(0, scroller.Offset.Y);
    });

    [Fact]
    public Task ReflectionFollowsTheFirstCovers() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        app.Go(Page.Collection);
        var collection = app.Get<CollectionViewModel>();
        await AppHarness.WaitAsync(() => collection.Art.MenuPosters.Count == 2);
        var before = collection.Art.MenuPosters;

        await collection.ReanalyzeAsync(collection.ToComplete[^1], refresh: false);
        Assert.Same(before, collection.Art.MenuPosters);

        collection.FilterIndex = (int)CollectionFilter.Complete;
        await AppHarness.WaitAsync(() => collection.Art.MenuPosters.Count == 1);
        collection.FilterIndex = (int)CollectionFilter.NoMatch; // sem capa
        await AppHarness.WaitAsync(() => collection.Art.MenuPosters.Count == 0);
    });

    [Fact]
    public Task OneMissingEpisodeIsSingular() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(1, 0, arrange: a => a.Library.File("Falta 01/Falta 01 S01E02.mkv"));

        var series = Assert.Single(app.Get<CollectionViewModel>().Series);
        Assert.Equal("Falta 1", series.StatusText);
        Assert.Equal("Falta 1", Assert.Single(series.AllSeasons).StateText);
    });

    [Fact]
    public Task CardsSayWhatIsMissing() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        app.Go(Page.Collection);

        string[] InCard(string name) => [.. Card(app, name).GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text!)];
        Assert.Equal(["3 de 8", "Dark", "Faltam 5"], InCard("Dark").Order(StringComparer.Ordinal));
        Assert.Equal(["Pasta desconhecida", "Sem correspondência"], InCard("Pasta desconhecida").Order(StringComparer.Ordinal));
        Assert.Equal(["2 episódios", "Chernobyl"], InCard("Chernobyl").Order(StringComparer.Ordinal));
        Assert.Contains(Texts(app), t => t == "7 episódios faltando em 2 séries");
        Assert.Contains(Texts(app), t => t == "1 sem correspondência");
        Assert.Contains(Texts(app), t => t == "1 série");
    });

    [Theory]
    [InlineData(AppTheme.Light)]
    [InlineData(AppTheme.Dark)]
    public Task BadgeIsReadableOverWhiteCovers(AppTheme theme) => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(3, 3, theme: theme, arrange: a => PaintCovers(a, Colors.White));
        await AppHarness.WaitAsync(() => Posters(app).All(p => p.Source is not null));
        var badge = Card(app, "Falta 01").GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "1 de 3");
        var place = Place(badge, app);

        var background = Pixels.Of(app.Window)[place.Center.X, place.Top - 2];

        Assert.True(Wcag.Contrast(((ISolidColorBrush)badge.Foreground!).Color, background) >= Wcag.MinimumForText, background.ToString());
    });

    [Fact]
    public Task OnlyVisibleCardsAreCreated() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(60, 60);

        Assert.InRange(View(app).GetVisualDescendants().OfType<PosterListItem>().Count(), 10, 30);
    });

    [Fact]
    public Task AllCommandsAreReachable() => Ui.Run(async () =>
    {
        using var app = new AppHarness(SampleLibrary.Arrange);
        app.Go(Page.Collection);
        var collection = app.Get<CollectionViewModel>();
        var seen = new HashSet<ICommand>();
        void Look()
        {
            AppHarness.Pump();
            seen.UnionWith(ViewChecks.Commands(View(app)));
            seen.UnionWith(View(app).GetVisualDescendants().OfType<PosterList>().Where(l => l.IsEffectivelyVisible).Select(l => l.OpenCommand!));
            Assert.Empty(ViewChecks.IconButtonsWithoutName(View(app)));
        }

        Look();
        Assert.Contains(Texts(app), t => t == "Sua coleção está completa?");
        app.Net.HoldTmdb = new TaskCompletionSource();
        var analysis = collection.AnalyzeCommand.ExecuteAsync(null);
        Look();
        Assert.Contains(Texts(app), t => t == collection.ProgressText);
        app.Net.HoldTmdb.SetResult();
        await analysis;
        Look();

        Assert.Empty(new (string Name, ICommand Command)[]
        {
            ("ChooseFolder", collection.ChooseFolderCommand), ("RefreshCurrent", collection.RefreshCurrentCommand),
            ("AnalyzeCancel", collection.AnalyzeCancelCommand), ("RefreshAll", collection.RefreshAllCommand),
            ("ExportCsv", collection.ExportCsvCommand), ("ExportText", collection.ExportTextCommand), ("Open", collection.OpenCommand),
        }.Where(c => !seen.Contains(c.Command)).Select(c => c.Name));
    });

    [Fact]
    public Task FiltersAreButtons() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync(980, 620);
        app.Go(Page.Collection);
        var collection = app.Get<CollectionViewModel>();
        Assert.Equal(0, collection.FilterIndex); // abrir a tela não mexe no filtro

        foreach (var (text, filter) in new[] { ("Incompletas", CollectionFilter.Incomplete), ("Completas", CollectionFilter.Complete), ("Sem correspondência", CollectionFilter.NoMatch), ("Todas", CollectionFilter.All) })
        {
            Click(app, View(app).GetVisualDescendants().OfType<Avalonia.Controls.Primitives.TabStripItem>().Single(t => t.Content as string == text));
            Assert.Equal((int)filter, collection.FilterIndex);
        }
        Assert.Empty(ViewChecks.Inside(new Rect(0, 0, 232, 620), app.Window.FindControl<ContentControl>("PageHost")!));
        Assert.All(View(app).GetVisualDescendants().OfType<GlassPanel>().Where(g => g.IsEffectivelyVisible), g => Assert.True(Place(g, app).Right <= 980 - 24));
    });

    private static void PaintCovers(AppHarness app, Color color)
    {
        foreach (var key in app.Net.Images.Keys.ToList()) app.Net.Images[key] = AppHarness.SolidImage(100, 150, color);
    }

    private static CollectionView View(AppHarness app) => app.Window.GetVisualDescendants().OfType<CollectionView>().Single();

    private static List<Shelf> Shelves(AppHarness app) => [.. View(app).GetVisualDescendants().OfType<Shelf>().Where(s => s.IsEffectivelyVisible)];

    private static List<PosterListItem> Cards(AppHarness app) => [.. View(app).GetVisualDescendants().OfType<PosterListItem>().Where(c => c.IsEffectivelyVisible)];

    private static PosterListItem Card(AppHarness app, string name) => Cards(app).Single(c => (c.DataContext as SeriesReportViewModel)?.Name == name);

    private static IEnumerable<PosterImage> Posters(AppHarness app) =>
        Cards(app).SelectMany(c => c.GetVisualDescendants().OfType<PosterImage>()).Where(p => ViewChecks.VisibleBounds(p) is { Width: > 1, Height: > 1 });

    private static ScrollViewer Scroller(Shelf shelf) => shelf.GetVisualDescendants().OfType<ScrollViewer>().First();

    private static ScrollViewer PageScroller(AppHarness app) => Shelves(app)[0].FindAncestorOfType<ScrollViewer>()!;

    private static IEnumerable<string> Texts(AppHarness app) =>
        View(app).GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "");

    private static TextBlock Title(AppHarness app, string text) => View(app).GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == text && t.IsEffectivelyVisible);

    private static string? Focused(AppHarness app) => ((app.Window.FocusManager!.GetFocusedElement() as Control)?.DataContext as SeriesReportViewModel)?.Name;

    private static Rect Place(Visual visual, AppHarness app) => new(visual.TranslatePoint(default, app.Window)!.Value, visual.Bounds.Size);

    private static void Press(AppHarness app, PhysicalKey key)
    {
        app.Window.KeyPressQwerty(key, RawInputModifiers.None);
        app.Window.KeyReleaseQwerty(key, RawInputModifiers.None);
        AppHarness.Pump();
        AppHarness.Pump();
    }

    private static void Click(AppHarness app, Control control)
    {
        var point = Place(control, app).Center;
        app.Window.MouseMove(point);
        app.Window.MouseDown(point, MouseButton.Left);
        app.Window.MouseUp(point, MouseButton.Left);
        AppHarness.Pump();
    }
}
