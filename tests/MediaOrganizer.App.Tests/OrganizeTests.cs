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
using MediaOrganizer.Core;
using MediaOrganizer.Core.Planning;
using MediaOrganizer.Core.State;

namespace MediaOrganizer.App.Tests;

public sealed class OrganizeTests
{
    [Fact]
    public Task AllCommandsAreReachable() => Ui.Run(async () =>
    {
        using var app = new AppHarness(a =>
        {
            SampleLibrary.Arrange(a);
            a.Library.File("Obra parecida/Obra.parecida.S01E01.mkv");
            a.Tmdb.Search("Obra parecida", "en-US", (9, "Nada a ver com isso", "Nada a ver com isso", "en"))
                .ShowWithSeasons(9, "Nada a ver com isso", "en", 1)
                .SeasonWithDates(9, 1, "en-US", (1, "Piloto", "2020-01-01"));
        });
        var organize = app.Get<OrganizeViewModel>();
        var seen = new HashSet<ICommand>();
        void Look()
        {
            AppHarness.Pump();
            seen.UnionWith(ViewChecks.Commands(View(app)));
        }

        Look();
        app.Net.HoldTmdb = new TaskCompletionSource();
        var analysis = organize.AnalyzeCommand.ExecuteAsync(null);
        Look();
        app.Net.HoldTmdb.SetResult();
        app.Net.HoldTmdb = null;
        await analysis;
        foreach (var folder in organize.Folders.ToList())
        {
            organize.SelectedFolder = folder;
            Look();
            if (!folder.HasJunk) continue;
            folder.IsJunkOpen = true;
            Look();
        }
        Assert.Contains(organize.Folders, f => f.LowConfidence);
        var folders = organize.Folders.ToList();

        // Sem o TMDb: primeiro o aviso com "usar títulos dos arquivos", depois o de tentar de novo.
        app.Tmdb.Offline = true;
        app.Library.File("Nova/Nova.S01E01.mkv");
        await organize.AnalyzeCommand.ExecuteAsync(null);
        Look();
        await organize.UseFileTitlesCommand.ExecuteAsync(null);
        Look();

        Assert.Empty(new (string Name, ICommand Command)[]
        {
            ("ChooseFolder", organize.ChooseFolderCommand), ("Analyze", organize.AnalyzeCommand), ("CancelAnalysis", organize.CancelAnalysisCommand),
            ("ForceAnalyze", organize.ForceAnalyzeCommand), ("UseFileTitles", organize.UseFileTitlesCommand), ("RetryTmdb", organize.RetryTmdbCommand),
            ("Apply", organize.ApplyCommand),
        }.Where(c => !seen.Contains(c.Command)).Select(c => c.Name));
        foreach (var (name, command) in new (string, Func<FolderViewModel, ICommand>)[]
        {
            ("ChangeMatch", f => f.ChangeMatchCommand), ("ConfirmMatch", f => f.ConfirmMatchCommand), ("Reanalyze", f => f.ReanalyzeCommand),
            ("OpenTmdb", f => f.OpenTmdbCommand), ("OpenFolder", f => f.OpenFolderCommand), ("SelectAll", f => f.SelectAllCommand),
            ("TrashJunk", f => f.TrashJunkCommand),
        })
            Assert.True(folders.Any(f => seen.Contains(command(f))), name);
    });

    [Fact]
    public Task TypedPathIsUsedByF5WithoutLeavingTheField() => Ui.Run(async () =>
    {
        using var app = new AppHarness(SampleLibrary.Arrange, settings: s => s.LastLibraryPath = Path.GetTempPath());
        var organize = app.Get<OrganizeViewModel>();
        var pill = app.Window.GetVisualDescendants().OfType<PathPill>().Single(p => p.IsEffectivelyVisible);

        pill.BeginEdit();
        app.Window.KeyTextInput(app.Library.Root);
        app.Window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        await AppHarness.WaitAsync(() => organize.HasResults);

        Assert.Equal(app.Library.Root, organize.LibraryPath);
        Assert.Contains(organize.Folders, f => f.Name == "Dark");
    });

    [Fact]
    public Task EscGivesUpTheTypedPath() => Ui.Run(() =>
    {
        using var app = new AppHarness();
        var pill = app.Window.GetVisualDescendants().OfType<PathPill>().Single(p => p.IsEffectivelyVisible);

        pill.BeginEdit();
        app.Window.KeyTextInput("/outra");
        app.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        AppHarness.Pump();

        Assert.False(pill.IsEditing);
        Assert.Equal(app.Library.Root, app.Get<OrganizeViewModel>().LibraryPath);
    });

    [Theory]
    [InlineData("Dark", 1280, 56, 56)]
    [InlineData("House of the Dragon", 1280, 34, 55)]
    [InlineData("Dark", 980, 40, 40)]
    [InlineData("Better Call Saul", 980, 24, 39)]
    public Task TitleShrinksInsteadOfBeingCut(string name, int width, double smallest, double largest) => Ui.Run(async () =>
    {
        using var app = new AppHarness(a =>
        {
            a.Library.File($"{name}/{name}.S01E01.mkv");
            a.Tmdb.Search(name, "en-US", (1, name, name, "en")).ShowWithSeasons(1, name, "en", 1).SeasonWithDates(1, 1, "en-US", (1, "Um", "2020-01-01"));
        }, width, width == 980 ? 620 : 820);
        await app.Get<OrganizeViewModel>().AnalyzeCommand.ExecuteAsync(null);
        AppHarness.Pump();

        var title = ((Control)Page(app).Hero!).GetVisualDescendants().OfType<HeroTitle>().Single();
        Assert.Equal(name, title.Text);
        Assert.False(title.TextLayout.TextLines[0].HasCollapsed, $"cortado com {title.FontSize} px em {title.Bounds.Width} px");
        Assert.InRange(title.FontSize, smallest, largest);
    });

    [Fact]
    public Task LongNameStaysOnOneLine() => Ui.Run(async () =>
    {
        var name = string.Concat(Enumerable.Repeat("Nome.De.Release.", 6))[..90];
        using var app = new AppHarness(a => a.Library.File($"{name}/video S01E01.mkv"), 980, 620);
        await app.Get<OrganizeViewModel>().AnalyzeCommand.ExecuteAsync(null);
        AppHarness.Pump();

        var page = Page(app);
        var title = ((Control)page.Hero!).GetVisualDescendants().OfType<HeroTitle>().Single();
        Assert.Equal(name, title.Text);
        Assert.True(title.Bounds.Height < 60);
        Assert.True(title.TextLayout.TextLines[0].HasCollapsed);
        Assert.Equal(name, ToolTip.GetTip(title));
        var buttons = ((Control)page.HeroActions!).GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).ToList();
        Assert.True(buttons.Count >= 3);
        Assert.All(buttons, b => Assert.InRange(Place(b, app).Right, 256, 980 - 24));
        Assert.True(Place(title, app).Right <= buttons.Min(b => Place(b, app).Left));
    });

    [Fact]
    public Task LastRowIsAboveTheBottomBar() => Ui.Run(async () =>
    {
        using var app = await OpenLongAsync();
        var bar = Place(BottomBar(app), app);
        var scroll = Scroller((Control)Page(app).Body!);

        scroll.ScrollToEnd();
        AppHarness.Pump();
        AppHarness.Pump();

        Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
        Assert.True(LastField(app) is { } last && Place(last, app).Bottom <= bar.Top);
        Assert.Equal("Longa S01E60 - Episódio 60.mkv", LastField(app).Text);
    });

    /// <summary>A folga do fim só existe quando o cartão chega à barra inferior.</summary>
    [Fact]
    public Task ShortCardEndsAfterItsLastRow() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        var organize = app.Get<OrganizeViewModel>();
        organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Dark");
        AppHarness.Pump();

        Assert.InRange(Place((Control)Page(app).Body!, app).Bottom - Place(LastField(app), app).Bottom, 0, 24);
        var lastItem = Visible<ListBoxItem>(app, _ => true).Max(i => Place(i, app).Bottom);
        Assert.InRange(Place((Control)Page(app).List!, app).Bottom - lastItem, 0, 24);
    });

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)] // aqui o cartão já ocupa a altura toda
    public Task ListStartsRightBelowTheCounts(int width, int height) => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync(width, height);
        var organize = app.Get<OrganizeViewModel>();
        double Gap() => Visible<ListBox>(app, _ => true).Min(l => Place(l, app).Top) -
                        Visible<TextBlock>(app, t => t.Text!.Contains("com problema", StringComparison.Ordinal)).Max(t => Place(t, app).Bottom);
        var before = Gap();

        app.Tmdb.Offline = true;
        app.Library.File("Nova/Nova.S01E01.mkv");
        await organize.AnalyzeCommand.ExecuteAsync(null);
        AppHarness.Pump();

        Assert.Equal(before, Gap());
    });

    [Fact]
    public Task FolderStatusIsNotCutInASmallWindow() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync(980, 620);

        var texts = Visible<TextBlock>(app, t => t.Classes.Contains("status") && t.FindAncestorOfType<ListBoxItem>() is not null);
        Assert.NotEmpty(texts);
        Assert.All(texts, t => Assert.DoesNotContain(t.TextLayout.TextLines, l => l.HasCollapsed));
    });

    [Fact]
    public Task ConflictIsExplainedInTheWarningColor() => Ui.Run(async () =>
    {
        using var app = new AppHarness(a =>
        {
            SampleLibrary.Arrange(a);
            a.Library.File("Dark/Season 1/Dark.S01E01.720p.mkv");
        });
        var organize = app.Get<OrganizeViewModel>();
        await organize.AnalyzeCommand.ExecuteAsync(null);
        organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Dark");
        AppHarness.Pump();

        var message = Visible<TextBlock>(app, t => t.Text == "Outro arquivo ficaria com este mesmo nome.").First();
        Application.Current!.TryGetResource("WarningBrush", app.Window.ActualThemeVariant, out var warning);
        Assert.Equal(((ISolidColorBrush)warning!).Color, ((ISolidColorBrush)message.Foreground!).Color);
    });

    [Fact]
    public Task KeyboardFocusIsNotHiddenByTheBottomBar() => Ui.Run(async () =>
    {
        using var app = await OpenLongAsync();
        var bar = Place(BottomBar(app), app);
        var behind = ((Control)Page(app).Body!).GetVisualDescendants().OfType<TextBox>().First(t => Place(t, app).Bottom > bar.Top);

        behind.Focus(NavigationMethod.Tab);
        AppHarness.Pump();
        AppHarness.Pump();

        Assert.True(Place(behind, app).Bottom <= bar.Top, $"{Place(behind, app)} {bar}");
    });

    [Fact]
    public Task FileListCreatesOnlyTheRowsOnScreen() => Ui.Run(async () =>
    {
        using var app = await OpenLongAsync();

        Assert.InRange(((Control)Page(app).Body!).GetVisualDescendants().OfType<TextBox>().Count(), 5, 25);
    });

    [Fact]
    public Task SelectionChangesArt() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        var organize = app.Get<OrganizeViewModel>();
        Assert.Equal(ArtLayout.Header, organize.Art.Layout);

        organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Dark");
        await AppHarness.WaitAsync(() => organize.Art.Backdrop is not null && app.Net.ImageRequests.Contains("w1280/dark-fundo.png"));
        var dark = organize.Art.Backdrop;
        organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Severance");
        await AppHarness.WaitAsync(() => organize.Art.Backdrop is { } art && art != dark);
        organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Pasta desconhecida");
        await AppHarness.WaitAsync(() => organize.Art.Backdrop is null);

        Assert.Same(organize.Art, app.Shell.PageArt);
    });

    [Fact]
    public Task FilteringTheListDoesNotBlinkTheArt() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        var organize = app.Get<OrganizeViewModel>();
        organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Dark");
        await AppHarness.WaitAsync(() => organize.Art.Backdrop is not null);
        var changes = 0;
        organize.Art.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(PageArt.Backdrop) ? 1 : 0;

        organize.SearchText = "dar";
        AppHarness.Pump();

        Assert.Equal("Dark", organize.SelectedFolder?.Name);
        Assert.Equal(0, changes);
    });

    [Fact]
    public Task AlreadyProcessedFolderHasArt() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        var organize = app.Get<OrganizeViewModel>();
        var dark = organize.Folders.Single(f => f.Name == "Dark");
        app.Get<LibraryAnalyzer>().RecordApplied(dark.Plan, [.. dark.SelectedItems]);
        app.Tmdb.Offline = true;

        await organize.AnalyzeCommand.ExecuteAsync(null);
        organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Dark");

        Assert.Equal(FolderStatus.AlreadyProcessed, organize.SelectedFolder.Status);
        Assert.NotNull(organize.SelectedFolder.PosterPath);
        await AppHarness.WaitAsync(() => organize.Art.Backdrop is not null);
    });

    [Theory]
    [InlineData(AppTheme.Light)]
    [InlineData(AppTheme.Dark)]
    public Task WhiteArtIsReadable(AppTheme theme) => Ui.Run(async () =>
    {
        using var app = new AppHarness(a =>
        {
            SampleLibrary.Arrange(a);
            foreach (var key in a.Net.Images.Keys.Where(k => k.StartsWith("w1280", StringComparison.Ordinal)).ToList())
                a.Net.Images[key] = AppHarness.SolidImage(1280, 720, Colors.White);
        }, theme: theme);
        var organize = app.Get<OrganizeViewModel>();
        await organize.AnalyzeCommand.ExecuteAsync(null);
        organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Dark");
        await AppHarness.WaitAsync(() => organize.Art.Backdrop is not null);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        AppHarness.Pump();
        var texts = View(app).GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible && t.Text is { Length: > 0 } && Place(t, app).Bottom < 268).ToList();
        Assert.Contains(texts, t => t.Text == "Dark");
        Assert.Contains(texts, t => t.Text!.StartsWith("2017, em ", StringComparison.Ordinal));

        Assert.Empty(ViewChecks.Unreadable(app.Window, texts));
    });

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task IconButtonsHaveNamesAndNothingGoesUnderTheMenu(int width, int height) => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync(width, height);
        var organize = app.Get<OrganizeViewModel>();

        foreach (var folder in organize.Folders.ToList())
        {
            organize.SelectedFolder = folder;
            AppHarness.Pump();
            Assert.Empty(ViewChecks.IconButtonsWithoutName(View(app)));
            Assert.Empty(ViewChecks.Inside(new Rect(0, 0, 232, height), app.Window.FindControl<ContentControl>("PageHost")!));
        }
    });

    [Fact]
    public Task JunkOpensInPlaceOfTheFiles() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        var organize = app.Get<OrganizeViewModel>();
        var dark = organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Dark");
        AppHarness.Pump();
        Assert.Equal("1 arquivo de lixo", dark.JunkText);
        Assert.Empty(Visible<CheckBox>(app, c => c.Content as string == "Season 1/RARBG.txt"));

        Click(app, Visible<ToggleButton>(app, b => b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == dark.JunkText)).Single());
        Assert.True(dark.IsJunkOpen);
        Assert.Single(Visible<CheckBox>(app, c => c.Content as string == "Season 1/RARBG.txt"));
        Assert.Empty(Visible<TextBox>(app, t => t.Classes.Contains("newname")));
        Assert.Equal(18, Place(Visible<CheckBox>(app, c => c.Content as string == "Season 1/RARBG.txt").Single(), app).Left - Place((Control)Page(app).Body!, app).Left);

        dark.RemoveJunk([.. dark.Junk]);
        AppHarness.Pump();
        Assert.False(dark.IsJunkOpen);
        Assert.NotEmpty(Visible<TextBox>(app, t => t.Classes.Contains("newname")));
    });

    /// <summary>"Desmarcar todos" e o filtro são dos arquivos, que o lixo esconde.</summary>
    [Fact]
    public Task FileActionsAreOffWhileJunkIsOpen() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        var organize = app.Get<OrganizeViewModel>();
        var dark = organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Dark");
        dark.IsJunkOpen = true;
        AppHarness.Pump();
        Button Unselect() => Visible<Button>(app, b => b.Content as string == "Desmarcar todos").Single();
        ToggleSwitch Filter() => Visible<ToggleSwitch>(app, t => t.Content as string == "Mostrar já no padrão").Single();

        Click(app, Unselect());
        Click(app, Filter());
        Assert.Equal(3, dark.SelectedCount);
        Assert.False(organize.ShowUnchangedFiles);

        dark.IsJunkOpen = false;
        AppHarness.Pump();
        Click(app, Filter());
        Assert.True(organize.ShowUnchangedFiles);
        Click(app, Unselect());
        Assert.Equal(0, dark.SelectedCount);
    });

    [Fact]
    public Task SelectAllSwitchesToUnselectAll() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        var organize = app.Get<OrganizeViewModel>();
        var dark = organize.SelectedFolder = organize.Folders.Single(f => f.Name == "Dark");
        AppHarness.Pump();

        Click(app, Visible<Button>(app, b => b.Content as string == "Desmarcar todos").Single());
        Assert.Equal(0, dark.SelectedCount);
        Click(app, Visible<Button>(app, b => b.Content as string == "Selecionar todos").Single());
        Assert.Equal(3, dark.SelectedCount);
    });

    [Fact]
    public Task FolderTexts() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        var folders = app.Get<OrganizeViewModel>().Folders.ToDictionary(f => f.Name);

        Assert.Equal("Dark", folders["Dark"].Title);
        Assert.Equal($"2017, em {Path.Combine(app.Library.Root, "Dark")}", folders["Dark"].Subtitle);
        Assert.Equal("Pasta desconhecida", folders["Pasta desconhecida"].Title);
        Assert.Equal($"em {Path.Combine(app.Library.Root, "Pasta desconhecida")}", folders["Pasta desconhecida"].Subtitle);
    });

    private static async Task<AppHarness> OpenLongAsync()
    {
        var app = new AppHarness(a =>
        {
            for (var i = 1; i <= 60; i++) a.Library.File($"Longa/Longa.S01E{i:00}.1080p.WEB.mkv");
            a.Tmdb.Search("Longa", "en-US", (5, "Longa", "Longa", "pt")).ShowWithSeasons(5, "Longa", "pt", 1)
                .SeasonWithDates(5, 1, "pt", [.. Enumerable.Range(1, 60).Select(i => (i, $"Episódio {i}", (string?)"2020-01-01"))]);
        });
        await app.Get<OrganizeViewModel>().AnalyzeCommand.ExecuteAsync(null);
        AppHarness.Pump();
        return app;
    }

    private static OrganizeView View(AppHarness app) => app.Window.GetVisualDescendants().OfType<OrganizeView>().Single();

    private static MediaPage Page(AppHarness app) => View(app).GetVisualDescendants().OfType<MediaPage>().Single();

    private static GlassPanel BottomBar(AppHarness app) => Page(app).GetVisualDescendants().OfType<GlassPanel>().Single(g => g.Kind == GlassKind.BottomBar);

    private static ScrollViewer Scroller(Control body) => body.GetVisualDescendants().OfType<ScrollViewer>()
        .First(s => s.IsEffectivelyVisible && s.GetVisualDescendants().OfType<TextBox>().Any(t => t.Classes.Contains("newname")) && s.FindAncestorOfType<TextBox>() is null);

    private static TextBox LastField(AppHarness app) =>
        Visible<TextBox>(app, t => t.Classes.Contains("newname")).MaxBy(t => Place(t, app).Bottom)!;

    private static List<T> Visible<T>(AppHarness app, Func<T, bool> where) where T : Control =>
        [.. View(app).GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible && where(c))];

    private static Rect Place(Visual visual, AppHarness app) => new(visual.TranslatePoint(default, app.Window)!.Value, visual.Bounds.Size);

    private static void Click(AppHarness app, Control control)
    {
        var point = Place(control, app).Center;
        app.Window.MouseDown(point, MouseButton.Left);
        app.Window.MouseUp(point, MouseButton.Left);
        AppHarness.Pump();
    }
}
