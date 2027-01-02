using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia.Headless;
using Avalonia.Input;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.Core.State;

namespace MediaOrganizer.App.Tests;

public sealed class CollectionViewModelTests
{
    [Fact]
    public Task NothingOpensAfterAnalysis() => Ui.Run(async () =>
    {
        using var app = await OpenAsync();
        var collection = app.Get<CollectionViewModel>();

        Assert.Null(collection.OpenSeries);
        Assert.True(collection.ShowShelves);
        Assert.Equal(["Dark", "Pasta desconhecida", "Severance"], collection.ToComplete.Select(s => s.Name));
        Assert.Equal(["Chernobyl"], collection.Completed.Select(s => s.Name));
        Assert.True(collection.ToComplete[1].IsProblem);
    });

    [Theory]
    [InlineData(1, "")]
    [InlineData(0, "dark")]
    public Task FilterOrSearchHidesTheShelves(int filter, string search) => Ui.Run(async () =>
    {
        using var app = await OpenAsync();
        var collection = app.Get<CollectionViewModel>();
        var changes = 0;
        collection.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(CollectionViewModel.ShowShelves) ? 1 : 0;

        (collection.FilterIndex, collection.SearchText) = (filter, search);

        Assert.False(collection.ShowShelves);
        Assert.True(changes > 0);
        Assert.Contains(collection.VisibleSeries, s => s.Name == "Dark");
        Assert.DoesNotContain(collection.VisibleSeries, s => s.Name == "Chernobyl");
    });

    [Fact]
    public Task NextFollowsVisibleOrder() => Ui.Run(async () =>
    {
        using var app = await OpenAsync();
        var collection = app.Get<CollectionViewModel>();

        collection.OpenCommand.Execute(collection.ToComplete[0]);
        Assert.False(collection.PreviousCommand.CanExecute(null));
        var names = new List<string> { collection.OpenSeries!.Name };
        while (collection.NextCommand.CanExecute(null))
        {
            collection.NextCommand.Execute(null);
            names.Add(collection.OpenSeries!.Name);
        }
        Assert.Equal(["Dark", "Pasta desconhecida", "Severance", "Chernobyl"], names);
        Assert.Same(collection.OpenSeries, collection.LastOpened);

        collection.BackCommand.Execute(null);
        Assert.Null(collection.OpenSeries);
        Assert.Equal("Chernobyl", collection.LastOpened?.Name);

        collection.FilterIndex = (int)CollectionFilter.Incomplete;
        collection.OpenCommand.Execute(collection.VisibleSeries[1]);
        Assert.Equal("Severance", collection.OpenSeries?.Name);
        Assert.False(collection.NextCommand.CanExecute(null));
        collection.PreviousCommand.Execute(null);
        Assert.Equal("Dark", collection.OpenSeries?.Name);
    });

    [Fact]
    public Task SeriesThatLeavesTheFilterStaysOpen() => Ui.Run(async () =>
    {
        using var app = await OpenAsync();
        var collection = app.Get<CollectionViewModel>();
        collection.FilterIndex = (int)CollectionFilter.Incomplete;
        var dark = collection.VisibleSeries[0];
        collection.OpenCommand.Execute(dark);
        foreach (var episode in new[] { "S01E04", "S01E05", "S02E01", "S02E02", "S02E03" }) app.Library.File($"Dark/Dark.{episode}.mkv");

        await collection.RefreshCurrentCommand.ExecuteAsync(null);

        Assert.True(dark.IsComplete);
        Assert.Same(dark, collection.OpenSeries);
        Assert.DoesNotContain(dark, collection.VisibleSeries);
        Assert.False(collection.PreviousCommand.CanExecute(null));
        collection.NextCommand.Execute(null);
        Assert.Equal("Severance", collection.OpenSeries?.Name);
    });

    [Fact]
    public Task NeighborsAreRightWhenOtherSeriesAlsoLeaveTheFilter() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenCollectionAsync(incomplete: 4, complete: 0);
        var collection = app.Get<CollectionViewModel>();
        collection.FilterIndex = (int)CollectionFilter.Incomplete;
        var (first, second, third, fourth) = (collection.VisibleSeries[0], collection.VisibleSeries[1], collection.VisibleSeries[2], collection.VisibleSeries[3]);
        foreach (var name in new[] { second.Name, third.Name })
            foreach (var episode in new[] { "S01E02", "S01E03" }) app.Library.File($"{name}/{name} {episode}.mkv");

        // A segunda demora a responder: a terceira, já aberta, sai do filtro antes dela.
        var slow = app.Net.HoldTmdb = new TaskCompletionSource();
        app.Net.HoldTmdbPath = "tv/1002";
        collection.OpenCommand.Execute(second);
        var refresh = collection.RefreshCurrentCommand.ExecuteAsync(null);
        collection.NextCommand.Execute(null);
        await collection.RefreshCurrentCommand.ExecuteAsync(null);
        Assert.Equal([first, second, fourth], collection.VisibleSeries);
        slow.SetResult();
        await refresh;

        Assert.Same(third, collection.OpenSeries);
        Assert.Equal([first, fourth], collection.VisibleSeries);
        collection.NextCommand.Execute(null);
        Assert.Same(fourth, collection.OpenSeries);
        collection.OpenCommand.Execute(third);
        collection.PreviousCommand.Execute(null);
        Assert.Same(first, collection.OpenSeries);
    });

    [Fact]
    public Task OpenSeriesSurvivesRunningAnalysis() => Ui.Run(async () =>
    {
        using var app = new AppHarness(SampleLibrary.Arrange);
        var collection = app.Get<CollectionViewModel>();
        app.Net.HoldTmdb = new TaskCompletionSource();
        app.Net.HoldTmdbPath = "tv/70523"; // Dark, que vem antes de Severance na prateleira
        var analysis = collection.AnalyzeCommand.ExecuteAsync(null);
        await AppHarness.WaitAsync(() => collection.ToComplete.Any(s => s.Name == "Severance") && collection.Completed.Count == 1);

        var severance = collection.ToComplete.Single(s => s.Name == "Severance");
        Assert.True(collection.HasResults);
        Assert.False(collection.ExportCsvCommand.CanExecute(null));
        collection.OpenCommand.Execute(severance);
        app.Net.HoldTmdb.SetResult();
        await analysis;

        Assert.Same(severance, collection.OpenSeries);
        Assert.Equal(["Dark", "Pasta desconhecida", "Severance"], collection.ToComplete.Select(s => s.Name));
        Assert.True(collection.ExportCsvCommand.CanExecute(null));
        collection.PreviousCommand.Execute(null);
        Assert.Equal("Pasta desconhecida", collection.OpenSeries?.Name);
    });

    [Fact]
    public Task RefreshCurrentUpdatesOnlyTheOpenSeries() => Ui.Run(async () =>
    {
        using var app = await OpenAsync();
        var collection = app.Get<CollectionViewModel>();
        collection.OpenCommand.Execute(collection.ToComplete[0]);
        app.Tmdb.Requests.Clear();

        await collection.RefreshCurrentCommand.ExecuteAsync(null);

        Assert.NotEmpty(app.Tmdb.Requests);
        Assert.All(app.Tmdb.Requests, r => Assert.StartsWith("tv/70523", r, StringComparison.Ordinal));
    });

    [Fact]
    public Task RefreshCurrentWithoutAnOpenSeriesChecksTheCollection() => Ui.Run(async () =>
    {
        using var app = new AppHarness(SampleLibrary.Arrange);
        var collection = app.Get<CollectionViewModel>();

        await collection.RefreshCurrentCommand.ExecuteAsync(null);

        Assert.Equal(4, collection.Series.Count);
    });

    /// <summary>F5 durante "atualizar tudo" não pode começar outra verificação por cima.</summary>
    [Fact]
    public Task SecondAnalysisDoesNotStartOverTheFirst() => Ui.Run(async () =>
    {
        using var app = new AppHarness(SampleLibrary.Arrange);
        var collection = app.Get<CollectionViewModel>();
        app.Net.HoldTmdb = new TaskCompletionSource();

        var all = collection.RefreshAllCommand.ExecuteAsync(null);
        Assert.False(collection.AnalyzeCommand.CanExecute(null));
        var second = collection.RefreshCurrentCommand.ExecuteAsync(null);
        app.Net.HoldTmdb.SetResult();
        await Task.WhenAll(all, second);

        Assert.Equal(4, collection.Series.Count);
    });

    [Fact]
    public Task RefreshKeepsSeason() => Ui.Run(async () =>
    {
        using var app = await OpenAsync();
        var collection = app.Get<CollectionViewModel>();
        var dark = collection.ToComplete[0];
        Assert.Equal(1, dark.SelectedSeason?.Season.Season);
        dark.SelectedSeason = dark.AllSeasons[1];

        await collection.ReanalyzeAsync(dark, refresh: true);

        Assert.Equal(2, dark.SelectedSeason?.Season.Season);
        Assert.Contains(dark.SelectedSeason, dark.AllSeasons);
    });

    [Fact]
    public Task RemovedFolderIsReportedInsteadOfClosingTheApp() => Ui.Run(async () =>
    {
        using var app = await OpenAsync();
        var collection = app.Get<CollectionViewModel>();
        var dark = collection.ToComplete[0];
        collection.OpenCommand.Execute(dark);
        Directory.Delete(Path.Combine(app.Library.Root, "Dark"), recursive: true);

        await collection.RefreshCurrentCommand.ExecuteAsync(null);

        Assert.True(app.Shell.Shell.Toast?.IsError);
        Assert.False(dark.IsBusy);
        Assert.Equal(3, dark.Report.Present);
    });

    [Fact]
    public Task ChangingTheLibraryFolderClosesTheSeries() => Ui.Run(async () =>
    {
        using var app = await OpenAsync();
        var collection = app.Get<CollectionViewModel>();
        collection.OpenCommand.Execute(collection.ToComplete[0]);

        collection.LibraryPath = app.Library.Base;

        Assert.Null(collection.OpenSeries);
        Assert.Null(collection.LastOpened);
        Assert.Empty(collection.ToComplete);
        Assert.Empty(collection.Completed);
        Assert.False(collection.HasResults);
    });

    [Fact]
    public Task EscClosesDialogBeforeSeries() => Ui.Run(async () =>
    {
        using var app = await OpenAsync();
        var collection = app.Get<CollectionViewModel>();
        collection.OpenCommand.Execute(collection.ToComplete[0]);
        var identifying = collection.OpenSeries!.IdentifyCommand.ExecuteAsync(null);
        Assert.NotNull(app.Shell.Shell.Dialog);
        AppHarness.Pump();

        app.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await identifying;
        Assert.Null(app.Shell.Shell.Dialog);
        Assert.NotNull(collection.OpenSeries);

        app.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.Null(collection.OpenSeries);
    });

    [Fact]
    public Task SeriesTexts() => Ui.Run(async () =>
    {
        using var app = await OpenAsync();
        var series = app.Get<CollectionViewModel>().Series.ToDictionary(s => s.Name);

        Assert.Equal("3 de 8", series["Dark"].PresentText);
        Assert.Equal("2017, 2 temporadas, 8 episódios", series["Dark"].TotalsText);
        Assert.Equal("2017, 1 temporada, 2 episódios", series["Chernobyl"].TotalsText);
        Assert.Equal("Sem correspondência", series["Pasta desconhecida"].TotalsText);
        Assert.Null(series["Pasta desconhecida"].SelectedSeason);
    });

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public Task ManySeasonsBecomeAListAndSpecialsComeLast(int seasons, bool list) => Ui.Run(async () =>
    {
        using var app = new AppHarness(a =>
        {
            a.Library.File("Longa/Longa.S01E01.mkv");
            a.Library.File("Longa/Longa.S00E01.mkv");
            a.Tmdb.Search("Longa", "en-US", (5, "Longa", "Longa", "en")).ShowWithSeasons(5, "Longa", "en", [.. Enumerable.Range(0, seasons + 1)]);
            for (var s = 0; s <= seasons; s++) a.Tmdb.SeasonWithDates(5, s, "en-US", (1, "Um", "2020-01-01"));
        }, settings: s => s.IncludeSpecials = true);
        var collection = app.Get<CollectionViewModel>();
        await collection.AnalyzeCommand.ExecuteAsync(null);
        var series = Assert.Single(collection.Series);

        Assert.Equal(list, series.UseSeasonList);
        Assert.Equal(seasons + 1, series.AllSeasons.Count);
        Assert.Equal("Especiais", series.AllSeasons[^1].Title);
        Assert.Equal("Temporada 1", series.SelectedSeason?.Title);
    });

    [Fact]
    public void SyncKeepsUntouchedItems()
    {
        var target = new ObservableCollection<string>(["a", "b", "c", "d"]);
        var changes = new List<NotifyCollectionChangedAction>();
        target.CollectionChanged += (_, e) => changes.Add(e.Action);

        CollectionSync.Apply(target, ["a", "c", "e", "d"]);

        Assert.Equal(["a", "c", "e", "d"], target);
        Assert.Equal([NotifyCollectionChangedAction.Remove, NotifyCollectionChangedAction.Add], changes);
    }

    [Theory]
    [InlineData("abcd", "dcba")]
    [InlineData("", "abc")]
    [InlineData("abc", "")]
    [InlineData("abc", "xbyaz")]
    public void SyncReachesAnyOrder(string from, string to)
    {
        var target = new ObservableCollection<char>(from);

        CollectionSync.Apply(target, [.. to]);

        Assert.Equal(to.ToCharArray(), target);
    }

    [Fact]
    public Task CancelStopsRefreshingEverything() => Ui.Run(async () =>
    {
        using var app = new AppHarness(SampleLibrary.Arrange);
        var collection = app.Get<CollectionViewModel>();
        app.Net.HoldTmdb = new TaskCompletionSource(); // nunca responde: só o Cancelar termina
        var refresh = collection.RefreshAllCommand.ExecuteAsync(null);
        await AppHarness.WaitAsync(() => collection.IsAnalyzing);

        collection.AnalyzeCancelCommand.Execute(null);
        await refresh.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.False(collection.IsAnalyzing);
        Assert.Equal("Verificação cancelada.", app.Get<Services.ShellServices>().Toast?.Message);
        Assert.True(collection.RefreshAllCommand.CanExecute(null));
    });

    /// <summary>A biblioteca de exemplo na Coleção: Dark e Severance incompletas, Chernobyl completa e uma pasta sem correspondência.</summary>
    private static async Task<AppHarness> OpenAsync()
    {
        var app = new AppHarness(SampleLibrary.Arrange);
        app.Go(Services.Page.Collection);
        await app.Get<CollectionViewModel>().AnalyzeCommand.ExecuteAsync(null);
        return app;
    }
}
