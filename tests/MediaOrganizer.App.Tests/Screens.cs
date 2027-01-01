using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.App.Views;
using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.State;
using MediaOrganizer.Core.Subtitles;
using Microsoft.Extensions.DependencyInjection;
using Page = MediaOrganizer.App.Services.Page;

namespace MediaOrganizer.App.Tests;

/// <summary>Fotografa as telas em <c>artifacts/telas/</c>, para conferir a olho. Só roda a pedido (<c>--explicit only</c>).</summary>
public sealed class Screens
{
    [Theory(Explicit = true)]
    [InlineData("claro")]
    [InlineData("escuro")]
    public Task Pages(string theme) => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync(theme: theme == "escuro" ? AppTheme.Dark : AppTheme.Light);
        await AppHarness.WaitAsync(() => app.Net.ImageRequests.Count >= 3);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        app.Shot($"organizar-{theme}");
        app.Go(Page.Collection);
        app.Shot($"colecao-{theme}");
        app.Go(Page.Subtitles);
        app.Shot($"legendas-{theme}");
        app.Go(Page.History);
        app.Shot($"historico-{theme}");
        app.Go(Page.Settings);
        app.Shot($"configuracoes-{theme}");
    });

    [Theory(Explicit = true)]
    [InlineData("claro")]
    [InlineData("escuro")]
    public Task Organize(string theme) => Ui.Run(async () =>
    {
        var appTheme = theme == "escuro" ? AppTheme.Dark : AppTheme.Light;
        foreach (var (size, width, height) in new[] { ("g", 1280, 820), ("p", 980, 620) })
        {
            using var app = new AppHarness(a =>
            {
                SampleLibrary.Arrange(a);
                a.Library.File("Conflito/Dark.S01E01.720p.mkv");
                a.Library.File("Conflito/Dark.S01E01.1080p.mkv");
                a.Library.File("Longa.Serie.Com.Nome.De.Release.Enorme.2017.S01.1080p.WEB-DL.DDP5.1.Atmos.H.264-GRUPO/ep S01E01.mkv");
                for (var i = 1; i <= 30; i++) a.Library.File($"Muitos/Muitos.S01E{i:00}.1080p.WEB.mkv");
                a.Tmdb.Search("Conflito", "en-US", (70523, "Dark", "Dark", "de"))
                    .Search("Muitos", "en-US", (7, "Muitos", "Muitos episódios", "pt")).ShowWithSeasons(7, "Muitos", "pt", 1)
                    .SeasonWithDates(7, 1, "pt", [.. Enumerable.Range(1, 30).Select(i => (i, $"Episódio {i}", (string?)"2020-01-01"))]);
                a.Net.Images["w1280/severance-fundo.png"] = AppHarness.SolidImage(1280, 720, Avalonia.Media.Colors.White);
            }, width, height, appTheme);
            var organize = app.Get<OrganizeViewModel>();
            async Task ShotAsync(string name)
            {
                await Task.Delay(350, TestContext.Current.CancellationToken);
                app.Shot($"org-{name}-{size}-{theme}");
            }

            await ShotAsync("vazio");
            app.Net.HoldTmdb = new TaskCompletionSource();
            var analysis = organize.AnalyzeCommand.ExecuteAsync(null);
            await ShotAsync("analisando");
            app.Net.HoldTmdb.SetResult();
            app.Net.HoldTmdb = null;
            await analysis;
            foreach (var name in new[] { "Dark", "Conflito", "Muitos", "Severance", "Longa.Serie.Com.Nome.De.Release.Enorme.2017.S01.1080p.WEB-DL.DDP5.1.Atmos.H.264-GRUPO" })
            {
                organize.SelectedFolder = organize.Folders.Single(f => f.Name == name);
                await ShotAsync(name[..4].ToLowerInvariant());
            }
            organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Dark");
            organize.SelectedFolder.IsJunkOpen = true;
            await ShotAsync("lixo");
            app.Tmdb.Offline = true;
            app.Library.File("Nova/Nova.S01E01.mkv");
            await organize.AnalyzeCommand.ExecuteAsync(null);
            await ShotAsync("semtmdb");
        }
    });

    /// <summary>Todos os controles e estados numa folha só.</summary>
    [Theory(Explicit = true)]
    [InlineData("claro", "g", 1280, 900)]
    [InlineData("claro", "p", 980, 620)]
    [InlineData("escuro", "g", 1280, 900)]
    [InlineData("escuro", "p", 980, 620)]
    public Task Collection(string theme, string size, int width, int height) => Ui.Run(async () =>
    {
        var appTheme = theme == "escuro" ? AppTheme.Dark : AppTheme.Light;
        async Task ShotAsync(AppHarness app, string name)
        {
            await Task.Delay(350, TestContext.Current.CancellationToken);
            app.Shot($"col-{name}-{size}-{theme}");
        }

        using (var app = new AppHarness(SampleLibrary.Arrange, width, height, appTheme))
        {
            app.Go(Page.Collection);
            var collection = app.Get<CollectionViewModel>();
            await ShotAsync(app, "vazio");
            app.Net.HoldTmdb = new TaskCompletionSource();
            var analysis = collection.AnalyzeCommand.ExecuteAsync(null);
            await ShotAsync(app, "verificando");
            app.Net.HoldTmdb.SetResult();
            await analysis;
            await ShotAsync(app, "poucas");
        }

        using (var app = await SampleLibrary.OpenCollectionAsync(100, 100, width, height, appTheme))
        {
            var collection = app.Get<CollectionViewModel>();
            await ShotAsync(app, "muitas");
            var shelf = app.Window.GetVisualDescendants().OfType<Shelf>().First(s => s.IsEffectivelyVisible);
            shelf.GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Avalonia.Vector(600, 0);
            app.Window.MouseMove(shelf.TranslatePoint(new Point(400, 200), app.Window)!.Value);
            await ShotAsync(app, "rolada");
            shelf.FocusItem(collection.ToComplete[3], reveal: false);
            await ShotAsync(app, "foco");
            collection.FilterIndex = 1;
            await ShotAsync(app, "filtro");
            collection.SearchText = "nada";
            await ShotAsync(app, "nada");
            app.Window.GetVisualDescendants().OfType<PathPill>().Single(p => p.IsEffectivelyVisible).GetVisualDescendants().OfType<Button>().First()
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
            await ShotAsync(app, "caminho");
        }

        using (var app = await SampleLibrary.OpenCollectionAsync(6, 12, width, height, appTheme, a =>
        {
            foreach (var key in a.Net.Images.Keys.ToList()) a.Net.Images[key] = AppHarness.SolidImage(100, 150, Avalonia.Media.Colors.White);
        })) await ShotAsync(app, "brancas");

        using (var app = new AppHarness(SampleLibrary.ArrangeAiring, width, height, appTheme,
            services: s => s.AddSingleton<TimeProvider>(new Clock(new DateTimeOffset(2026, 1, 2, 12, 0, 0, TimeSpan.Zero)))))
        {
            app.Go(Page.Collection);
            await app.Get<CollectionViewModel>().AnalyzeCommand.ExecuteAsync(null);
            await ShotAsync(app, "estreias");
        }
    });

    [Theory(Explicit = true)]
    [InlineData("claro", "g", 1280, 900)]
    [InlineData("claro", "p", 980, 620)]
    [InlineData("escuro", "g", 1280, 900)]
    [InlineData("escuro", "p", 980, 620)]
    public Task Series(string theme, string size, int width, int height) => Ui.Run(async () =>
    {
        const string longName = "Aventuras Muito Longas de um Certo Grupo";
        using var app = new AppHarness(a =>
        {
            int[] seasons = [.. Enumerable.Range(0, 11)];
            a.Tmdb.Search("Severance", "en-US", (95396, "Severance", "Severance", "en")).ShowWithSeasons(95396, longName, "en", new MediaArt(null, "/branca.png"), seasons);
            foreach (var season in seasons)
                a.Tmdb.SeasonWithDates(95396, season, "en-US", (1, "Um título de episódio comprido demais para caber na coluna da tabela sem ser cortado", "2019-05-01"),
                    (2, "Dois", "2019-05-08"), (3, "Três", null), (4, "Quatro", null));
            a.Library.File("Severance/Severance.S01E03.mkv");
            a.Library.File("Severance/Severance.S00E01.mkv");
            a.Library.File("Sem Arte/Sem Arte S01E01.mkv");
            a.Tmdb.Search("Sem Arte", "en-US", (9, "Sem Arte", "Sem Arte", "en")).ShowWithSeasons(9, "Sem Arte", "en", 1)
                .SeasonWithDates(9, 1, "en-US", (1, "Único", "2019-05-01"));
            SampleLibrary.Arrange(a);
            a.Net.Images["w1280/branca.png"] = AppHarness.SolidImage(1280, 720, Avalonia.Media.Colors.White);
        }, width, height, theme == "escuro" ? AppTheme.Dark : AppTheme.Light);
        app.Go(Page.Collection);
        var collection = app.Get<CollectionViewModel>();
        await collection.AnalyzeCommand.ExecuteAsync(null);
        async Task ShotAsync(string name)
        {
            await Task.Delay(350, TestContext.Current.CancellationToken);
            app.Shot($"serie-{name}-{size}-{theme}");
        }

        foreach (var (folder, name) in new[] { ("Severance", "branca"), ("Sem Arte", "semarte"), ("Pasta desconhecida", "semtmdb"), ("Dark", "dark") })
        {
            collection.OpenCommand.Execute(collection.Series.Single(s => s.FolderName == folder));
            await ShotAsync(name);
            if (name != "branca") continue;
            collection.OpenSeries!.SelectedSeason = collection.OpenSeries.AllSeasons[^1];
            app.Window.GetVisualDescendants().OfType<SeriesView>().Single().GetVisualDescendants().OfType<ComboBox>().Single().IsDropDownOpen = true;
            await ShotAsync("lista");
            app.Window.GetVisualDescendants().OfType<SeriesView>().Single().GetVisualDescendants().OfType<ComboBox>().Single().IsDropDownOpen = false;
        }
        app.Window.GetVisualDescendants().OfType<SeriesView>().Single().GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Avalonia.Vector(0, 150);
        await ShotAsync("rolada");
        app.Net.HoldTmdb = new TaskCompletionSource();
        var refresh = collection.OpenSeries!.RefreshCommand.ExecuteAsync(null);
        await ShotAsync("atualizando");
        app.Net.HoldTmdb.SetResult();
        app.Net.HoldTmdb = null;
        await refresh;
        app.Tmdb.Offline = true;
        await collection.OpenSeries.RefreshCommand.ExecuteAsync(null);
        await ShotAsync("erro");
    });

    [Theory(Explicit = true)]
    [InlineData("claro", "g", 1280, 820)]
    [InlineData("claro", "p", 980, 620)]
    [InlineData("escuro", "g", 1280, 820)]
    [InlineData("escuro", "p", 980, 620)]
    public Task Subtitles(string theme, string size, int width, int height) => Ui.Run(async () =>
    {
        var site = new FakeSubtitleProvider("OpenSubtitles") { RemainingDownloads = 18 };
        using var app = await SampleLibrary.OpenSubtitlesAsync(site, width, height, theme == "escuro" ? AppTheme.Dark : AppTheme.Light);
        var subtitles = app.Get<SubtitlesViewModel>();
        async Task ShotAsync(string name)
        {
            await Task.Delay(350, TestContext.Current.CancellationToken);
            app.Shot($"leg-{name}-{size}-{theme}");
        }
        void Select(string name) => subtitles.SelectedFolder = subtitles.Folders.Single(f => f.FolderName == name);

        Select("Dark");
        await ShotAsync("faltantes");
        Select("Chernobyl");
        await ShotAsync("completo");
        Select("Severance");
        await ShotAsync("nada");
        Select("Pasta desconhecida");
        await ShotAsync("semcorresp");
        Select("Dark");
        var video = subtitles.SelectedFolder!.Videos[0];
        await video.VerifySyncCommand.ExecuteAsync(null);
        var item = video.Items.Single();
        await ShotAsync("sincronia");
        item.SelectedOption = item.Options.Single(o => o.Candidate.ReleaseName!.EndsWith("ATRASADA", StringComparison.Ordinal));
        await ShotAsync("atrasada");

        site.HoldDownloads = new TaskCompletionSource();
        var download = subtitles.DownloadSelectedCommand.ExecuteAsync(null);
        await ShotAsync("baixando");
        site.HoldDownloads.SetResult();
        await download;
        app.Get<SubtitleProviderSet>().Report(new SubtitleProviderException(site.Name, SubtitleProviderError.QuotaExceeded,
            "Cota diária do OpenSubtitles esgotada; volta em 5 h. As outras legendas podem vir do SubDL e do SubSource."));
        subtitles.IsMovies = true;
        subtitles.IsMovies = false;
        await ShotAsync("vazio");
        await subtitles.AnalyzeCommand.ExecuteAsync(null);
        await ShotAsync("aviso");
    });

    [Theory(Explicit = true)]
    [InlineData("claro", "g", 1280, 820)]
    [InlineData("claro", "p", 980, 620)]
    [InlineData("escuro", "g", 1280, 820)]
    [InlineData("escuro", "p", 980, 620)]
    public Task Others(string theme, string size, int width, int height) => Ui.Run(async () =>
    {
        var appTheme = theme == "escuro" ? AppTheme.Dark : AppTheme.Light;
        string Name(string state) => $"out-{state}-{size}-{theme}";

        using (var app = OtherViewsTests.OpenOnboarding(width, height, appTheme))
        {
            app.Shot(Name("inicio"));
            var onboarding = (OnboardingViewModel)app.Shell.CurrentPage!;
            onboarding.ApiKey = "chave errada";
            app.Tmdb.Failure = System.Net.HttpStatusCode.Unauthorized;
            await onboarding.TestKeyCommand.ExecuteAsync(null);
            app.Shot(Name("inicio-recusada"));
        }
        using (var app = OtherViewsTests.OpenHistory(width, height, appTheme))
        {
            app.Get<HistoryViewModel>().Batches[1].IsExpanded = true;
            app.Shot(Name("historico"));
            var shell = app.Get<ShellServices>();
            app.Get<HistoryViewModel>().Batches[0].RemoveBackupsCommand.Execute(null);
            app.Shot(Name("confirmar"));
            shell.Dialog!.Cancel();
            app.Get<HistoryViewModel>().Batches[0].UndoCommand.Execute(null);
            app.Shot(Name("desfazer"));
            shell.Dialog!.Cancel();
            await SampleLibrary.OpenMatchAsync(app);
            await Task.Delay(350, TestContext.Current.CancellationToken);
            app.Shot(Name("correspondencia"));
            shell.Dialog!.Cancel();
        }
        using (var app = await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles") { RemainingDownloads = 18 }, width, height, appTheme))
        {
            app.Get<ShellServices>().ShowToast("Desfeito com 3 erro(s). Primeiro erro: não foi possível mover o arquivo porque ele está aberto em outro programa.",
                isError: true, actionText: "Tentar de novo", action: () => Task.CompletedTask);
            await Task.Delay(350, TestContext.Current.CancellationToken);
            app.Shot(Name("notificacao"));
        }
    });

    [Theory(Explicit = true)]
    [InlineData("claro")]
    [InlineData("escuro")]
    public Task SettingsPage(string theme) => Ui.Run(async () =>
    {
        foreach (var (size, width, height) in new[] { ("g", 1280, 820), ("p", 980, 620) })
        {
            using var app = new AppHarness(width: width, height: height, theme: theme == "escuro" ? AppTheme.Dark : AppTheme.Light,
                settings: s => (s.OpenSubtitles.ApiKey, s.SubDl.ApiKey, s.MkvMergePath) = ("chave-de-exemplo", "chave", "/caminho/que/nao/existe/e/que/e/bem/comprido/para/caber/no/campo/mkvmerge"));
            app.Tmdb.Route("configuration", "{}");
            app.Go(Page.Settings);
            var settings = app.Get<SettingsViewModel>();
            await settings.TestKeyCommand.ExecuteAsync(null);
            await settings.TestMkvMergeCommand.ExecuteAsync(null);
            app.Window.GetVisualDescendants().OfType<ToggleButton>().First(b => b.Classes.Contains("line")).IsChecked = true;
            AppHarness.Pump();
            var scroller = app.Window.GetVisualDescendants().OfType<SettingsView>().Single().GetVisualDescendants().OfType<ScrollViewer>().First();
            for (var page = 0; page * height < scroller.Extent.Height; page++)
            {
                scroller.Offset = new Vector(0, page * (height - 60));
                app.Shot($"conf-{page + 1}-{size}-{theme}");
            }
        }
    });

    /// <summary>O aviso no menu e o grupo "Sobre", com versão nova e durante o download.</summary>
    [Theory(Explicit = true)]
    [InlineData("claro")]
    [InlineData("escuro")]
    public Task Update(string theme) => Ui.Run(async () =>
    {
        foreach (var (size, width, height) in new[] { ("g", 1280, 820), ("p", 980, 620) })
        {
            var installer = new FakeInstaller { Hold = new TaskCompletionSource() };
            using var app = new AppHarness(a => a.Net.LatestRelease = "v99.0.0", width, height, theme == "escuro" ? AppTheme.Dark : AppTheme.Light,
                services: s => s.AddSingleton<MediaOrganizer.Core.Updates.IUpdateInstaller>(installer));
            await AppHarness.WaitAsync(() => app.Shell.Updates.ShowsNotice);
            app.Shell.Updates.ShowCommand.Execute(null);
            app.Shot($"atual-nova-{size}-{theme}");
            app.Shell.Updates.UpdateCommand.Execute(null);
            await AppHarness.WaitAsync(() => installer.Progress is not null);
            installer.Progress!.Report(0.4);
            await AppHarness.WaitAsync(() => app.Shell.Updates.Status!.EndsWith("40%", StringComparison.Ordinal));
            app.Shot($"atual-baixando-{size}-{theme}");
            app.Shell.Updates.UpdateCancelCommand.Execute(null);
            app.Shell.Shell.ShowToast("Não foi possível trocar o programa. Baixe a versão nova pela página.", isError: true);
            app.Shot($"atual-falhou-{size}-{theme}");
        }
    });

    [Theory(Explicit = true)]
    [InlineData("claro")]
    [InlineData("escuro")]
    public Task Controls(string theme) => Ui.Run(() =>
    {
        var focused = new Button { Content = "Com foco" };
        var combo = new ComboBox { ItemsSource = (string[])["Todas as pastas", "Com alterações"], SelectedIndex = 0 };
        var window = new Window
        {
            Width = 900,
            Height = 620,
            Content = Styled(new Border
            {
                Margin = new Thickness(20),
                Child = new StackPanel
                {
                    Spacing = 14,
                    Children =
                    {
                        Text("Título de página", "h1"), Text("Título de seção", "h2"), Text("Título de linha", "h3"),
                        Row(Button("Comum"), Button("Principal", "accent"), Button("Apagar", "danger"), Button("Discreto", "subtle"), Button("x", "icon"),
                            new Button { Content = "Desligado", IsEnabled = false }, focused),
                        Row(Styled(new TabStrip { ItemsSource = (string[])["Séries", "Filmes"] }, "segmented"), new ToggleSwitch { IsChecked = true }, new ToggleSwitch(),
                            new CheckBox { Content = "Marcado", IsChecked = true }, new CheckBox { Content = "Desmarcado" }),
                        Row(new TextBox { Width = 220, PlaceholderText = "Buscar" }, new TextBox { Width = 220, Text = "Preenchido" }, combo,
                            new NumericUpDown { Value = 5, Width = 150 }),
                        Styled(new TextBox { Text = "Dark S01E01 - Geheimnisse.mkv" }, "newname"),
                        new ProgressBar { Value = 40, Height = 6, MinHeight = 6 },
                        Row(Text("Neutro", "status"), Text("Alterações", "status", "changes"), Text("Revisar", "status", "review"),
                            Text("Pronto", "status", "done"), Text("Problema", "status", "problem")),
                    },
                },
            }, "card"),
        };
        Application.Current!.RequestedThemeVariant = theme == "escuro" ? ThemeVariant.Dark : ThemeVariant.Light;
        window.Show();
        focused.Focus(NavigationMethod.Tab);
        AppHarness.Shot(window, $"controles-{theme}");
        combo.IsDropDownOpen = true;
        AppHarness.Shot(window, $"controles-lista-{theme}");
        window.Close();
    });

    private static T Styled<T>(T control, params string[] classes) where T : Control
    {
        control.Classes.AddRange(classes);
        return control;
    }

    private static TextBlock Text(string text, params string[] classes) => Styled(new TextBlock { Text = text }, classes);

    private static Button Button(string text, params string[] classes) => Styled(new Button { Content = text }, classes);

    private static StackPanel Row(params Control[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        row.Children.AddRange(controls);
        return row;
    }
}
