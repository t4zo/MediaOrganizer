using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.Core.State;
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
