using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.App.Views;
using MediaOrganizer.Core.Collection;
using MediaOrganizer.Core.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Page = MediaOrganizer.App.Services.Page;

namespace MediaOrganizer.App.Tests;

public sealed class UpcomingShelfTests
{
    /// <summary>Uma sexta-feira.</summary>
    private static readonly DateOnly Today = new(2026, 1, 2);

    [Theory]
    [InlineData(0, "Hoje")]
    [InlineData(1, "Amanhã")]
    [InlineData(2, "Domingo")]
    [InlineData(3, "Segunda")]
    [InlineData(6, "Quinta")]
    [InlineData(7, "9 de jan")]
    [InlineData(30, "1º de fev")]
    public void DayIsSaidTheShortWay(int days, string text) => Assert.Equal(text, ReleaseText.Day(Today.AddDays(days), Today));

    public static TheoryData<EpisodeRef[], string> Groups => new()
    {
        { [E(1, 2, "Half Loop")], "S01E02 Half Loop" },
        { [E(1, 2, null)], "S01E02" },
        { [E(1, 2, "A"), E(1, 3, "B"), E(1, 4, "C")], "S01E02–E04" },
        { [E(1, 2, "A"), E(1, 4, "C"), E(1, 5, "D")], "S01E02 e mais 2" },
        { [E(1, 10, "A"), E(2, 1, "B")], "S01E10 e mais 1" },
    };

    [Theory]
    [MemberData(nameof(Groups))]
    public void EpisodesOfTheDayFitInOneLine(EpisodeRef[] episodes, string text) => Assert.Equal(text, ReleaseText.Episodes(episodes));

    private static EpisodeRef E(int season, int episode, string? title) => new(season, episode, title, Today);

    [Fact]
    public Task UpcomingIsSortedByDayAndThenByName() => Ui.Run(async () =>
    {
        using var app = await OpenAsync(Noon());
        var collection = app.Get<CollectionViewModel>();

        Assert.Equal(["Silo", "Andor", "Severance", "Fallout"], collection.Upcoming.Select(s => s.Name));
        Assert.Contains(collection.ToComplete, s => s.Name == "Silo"); // o de hoje também falta
    });

    [Fact]
    public Task CardsSayTheDayAndTheEpisode() => Ui.Run(async () =>
    {
        using var app = await OpenAsync(Noon());

        string[] InCard(string name) => [.. Card(Upcoming(app), name).GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text!)];
        Assert.Equal(["Hoje", "Silo", "S01E02 Order"], InCard("Silo"));
        Assert.Equal(["11 de jan", "Fallout", "S01E02–E04"], InCard("Fallout"));
        Assert.Equal("Hoje, S01E02 Order", AutomationProperties.GetHelpText(Card(Upcoming(app), "Silo")));
        Assert.Equal("Falta 1", AutomationProperties.GetHelpText(Card(ToComplete(app), "Silo")));
    });

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task ShelfIsFirstAndFollowsTheOthers(int width, int height) => Ui.Run(async () =>
    {
        using var app = await OpenAsync(Noon(), width, height);
        var collection = app.Get<CollectionViewModel>();
        var (title, next) = (Title(app, "Próximos episódios"), Title(app, "Para completar"));
        Assert.Equal(256, Place(title, app).Left);
        Assert.Equal(256, Place(Card(Upcoming(app), "Silo"), app).Left);
        Assert.True(Place(title, app).Bottom < Place(next, app).Top);
        Assert.Empty(ViewChecks.Inside(new Rect(0, 0, 232, height), app.Window.FindControl<ContentControl>("PageHost")!));

        collection.FilterIndex = (int)CollectionFilter.Incomplete;
        AppHarness.Pump();
        Assert.Empty(Shelves(app));
        collection.FilterIndex = (int)CollectionFilter.All;
        collection.SearchText = "s";
        AppHarness.Pump();
        Assert.Empty(Shelves(app));
    });

    [Fact]
    public Task NothingComingOutHidesTheShelf() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(3, 3);

        Assert.DoesNotContain(View(app).GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "Próximos episódios");
    });

    [Theory]
    [InlineData("tela")]
    [InlineData("janela")]
    public Task DatesFollowTheCalendar(string how) => Ui.Run(async () =>
    {
        var clock = Noon();
        using var app = await OpenAsync(clock);
        var collection = app.Get<CollectionViewModel>();
        var andor = collection.Upcoming.Single(s => s.Name == "Andor");
        Assert.Equal("Amanhã", andor.NextDayText);
        var requests = app.Tmdb.Requests.Count;

        clock.Now += TimeSpan.FromDays(1);
        if (how == "tela")
        {
            app.Go(Page.History);
            app.Go(Page.Collection);
        }
        else
        {
            app.Window.Activate();
            AppHarness.Pump();
        }

        // A de ontem sai, e a que estava a 31 dias entra.
        Assert.Equal(["Andor", "Severance", "Fallout", "Longe"], collection.Upcoming.Select(s => s.Name));
        Assert.Equal("Hoje", andor.NextDayText);
        Assert.Contains(Card(Upcoming(app), "Andor").GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Hoje");
        Assert.Equal(requests, app.Tmdb.Requests.Count);
    });

    [Fact]
    public Task GoingBackReturnsToTheShelfItWasOpenedFrom() => Ui.Run(async () =>
    {
        using var app = await OpenAsync(Noon());

        foreach (var shelf in new[] { Upcoming(app), ToComplete(app), Upcoming(app) })
        {
            Click(app, Card(shelf, "Silo"));
            Assert.Equal("Silo", app.Get<CollectionViewModel>().OpenSeries?.Name);
            app.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            AppHarness.Pump();
            AppHarness.Pump();

            var focused = Assert.IsType<PosterListItem>(app.Window.FocusManager!.GetFocusedElement());
            Assert.Equal("Silo", (focused.DataContext as SeriesReportViewModel)?.Name);
            Assert.Same(shelf, focused.FindAncestorOfType<Shelf>());
        }
    });

    [Fact]
    public Task ReflectionUsesTheFirstTwoShelves() => Ui.Run(async () =>
    {
        var clock = Noon();
        using var app = await OpenAsync(clock);
        // No dia seguinte, a primeira a estrear (Andor) não é a primeira de "Para completar" (Silo).
        clock.Now += TimeSpan.FromDays(1);
        var collection = app.Get<CollectionViewModel>().Refreshed();
        await AppHarness.WaitAsync(() => collection.Art.MenuPosters.Count == 2);

        Assert.Equal(["Andor", "Silo"], [collection.Upcoming[0].Name, collection.ToComplete[0].Name]);
        foreach (var (index, series) in new[] { (0, collection.Upcoming[0]), (1, collection.ToComplete[0]) })
            Assert.Same(await app.Get<ImageLoader>().LoadAsync(series.PosterPath, TmdbImageSize.W154), collection.Art.MenuPosters[index]);
    });

    private static Clock Noon() => new(new DateTimeOffset(Today, new TimeOnly(12, 0), TimeSpan.Zero));

    private static async Task<AppHarness> OpenAsync(Clock clock, int width = 1280, int height = 820)
    {
        var app = new AppHarness(SampleLibrary.ArrangeAiring, width, height, services: s => s.AddSingleton<TimeProvider>(clock));
        app.Go(Page.Collection);
        await app.Get<CollectionViewModel>().AnalyzeCommand.ExecuteAsync(null);
        AppHarness.Pump();
        return app;
    }

    private static CollectionView View(AppHarness app) => app.Window.GetVisualDescendants().OfType<CollectionView>().Single();

    private static List<Shelf> Shelves(AppHarness app) => [.. View(app).GetVisualDescendants().OfType<Shelf>().Where(s => s.IsEffectivelyVisible)];

    private static Shelf Upcoming(AppHarness app) => Shelves(app).Single(s => s.Classes.Contains("upcoming"));

    private static Shelf ToComplete(AppHarness app) => Shelves(app).Single(s => s.Classes.Contains("large"));

    private static PosterListItem Card(Shelf shelf, string name) =>
        shelf.GetVisualDescendants().OfType<PosterListItem>().Single(c => (c.DataContext as SeriesReportViewModel)?.Name == name);

    private static TextBlock Title(AppHarness app, string text) =>
        View(app).GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == text && t.IsEffectivelyVisible);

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
