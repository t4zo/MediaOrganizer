using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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

/// <summary>Histórico, boas-vindas, diálogos e notificação.</summary>
public sealed class OtherViewsTests
{
    [Fact]
    public Task HistoryCommandsAreReachable() => Ui.Run(() =>
    {
        using var app = OpenHistory();
        var batches = app.Get<HistoryViewModel>().Batches;

        var commands = ViewChecks.Commands(app.Window);

        Assert.Equal(["Legendas: Dark", "Dark, Severance e mais 3 pastas", "Chernobyl", "Blade Runner 2049"], batches.Select(b => b.Title));
        Assert.Equal(batches.Where(b => b.CanUndo), batches.Where(b => commands.Contains(b.UndoCommand)));
        Assert.Equal([batches[0]], batches.Where(b => commands.Contains(b.RemoveBackupsCommand)));
        Assert.Single(Texts(app.Window), t => t.Text == "Desfeito" && t.Classes.Contains("status"));
        Assert.All(batches, b => Assert.Contains(Texts(app.Window), t => t.Text == $"{b.When} · {b.KindText} · {b.Summary}"));
    });

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task HistoryOpensTheFilesOfABatch(int width, int height) => Ui.Run(() =>
    {
        using var app = OpenHistory(width, height);
        var batch = app.Get<HistoryViewModel>().Batches[1];
        var first = batch.Operations.First();
        Assert.DoesNotContain(Files(app), t => t.Text == first);

        // Com o teclado, para conferir também que a linha recebe o foco.
        var toggle = app.Window.GetVisualDescendants().OfType<ToggleButton>().Where(b => b.IsEffectivelyVisible && Texts(b).Any(t => t.Text == "Ver arquivos")).ElementAt(1);
        toggle.Focus(NavigationMethod.Tab);
        app.Window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        app.Window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        AppHarness.Pump();

        Assert.True(batch.IsExpanded);
        Assert.Equal(batch.Operations, Files(app).Select(t => t.Text));
        Assert.EndsWith("(erro: o arquivo está em uso)", Files(app)[^1].Text, StringComparison.Ordinal);
        Assert.All(Files(app), t => Assert.InRange(Place(t, app).Right, 232, width - 24));
    });

    [Fact]
    public Task HistoryTitleIsWhereTheOthersAre() => Ui.Run(() =>
    {
        using var app = OpenHistory();
        Point Title(Page page)
        {
            app.Go(page);
            return Place(Texts(app.Window).Single(t => t.Classes.Contains("h1")), app).Position;
        }

        Assert.Equal(Title(Page.Settings).Y, Title(Page.History).Y);
        Assert.Equal(Title(Page.Organize).X, Title(Page.History).X);
    });

    [Fact]
    public Task OnboardingCommandsAreReachable() => Ui.Run(() =>
    {
        using var app = OpenOnboarding();
        var onboarding = Assert.IsType<OnboardingViewModel>(app.Shell.CurrentPage);

        AssertReachable(app, onboarding.OpenTmdbCommand, onboarding.ChooseFolderCommand, onboarding.TestKeyCommand, onboarding.FinishCommand, onboarding.ContinueWithoutKeyCommand);
    });

    [Fact]
    public Task OnboardingShowsTheKeyResultInFull() => Ui.Run(async () =>
    {
        using var app = OpenOnboarding(980, 620);
        var onboarding = Assert.IsType<OnboardingViewModel>(app.Shell.CurrentPage);
        onboarding.ApiKey = "errada";
        app.Tmdb.Failure = System.Net.HttpStatusCode.Unauthorized;

        await onboarding.TestKeyCommand.ExecuteAsync(null);
        AppHarness.Pump();

        var status = Assert.Single(Texts(app.Window), t => t.Text == onboarding.KeyStatus);
        Assert.Equal("Chave recusada pelo TMDb. Confira se copiou a chave inteira.", status.Text);
        Assert.Contains("problem", status.Classes);
        Assert.InRange(Place(status, app).Right, 232, 980 - 24);
    });

    [Fact]
    public Task OnboardingStartsTheApp() => Ui.Run(() =>
    {
        using var app = OpenOnboarding();
        var onboarding = Assert.IsType<OnboardingViewModel>(app.Shell.CurrentPage);

        Click(app, ButtonWith(app, "Continuar sem chave"));

        Assert.False(app.Shell.IsOnboarding);
        Assert.IsType<OrganizeViewModel>(app.Shell.CurrentPage);
        Assert.True(app.Get<SettingsStore>().Current.SkipTmdbKey);
    });

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task MatchDialogFitsTheWindow(int width, int height) => Ui.Run(async () =>
    {
        using var app = new AppHarness(width: width, height: height);
        var dialog = await SampleLibrary.OpenMatchAsync(app);
        var card = Card(app);

        AssertReachable(app, dialog.SearchCommand, dialog.ConfirmCommand, dialog.CancelCommand);
        Assert.Equal(Place(card, app), ViewChecks.VisibleBounds(card));
        Assert.True(new Rect(20, 20, width - 40, height - 40).Contains(Place(card, app)));
        Assert.All(card.GetVisualDescendants().OfType<Control>().Where(c => c is Button or TextBox && c.FindAncestorOfType<ListBox>() is null && c.IsEffectivelyVisible),
            c => Assert.Equal(Place(c, app), ViewChecks.VisibleBounds(c)));

        // A série atual vem escolhida e identificada; a última da lista também pode ser alcançada.
        Assert.Equal(3, dialog.Selected!.Candidate.Id);
        Assert.Single(Texts(card), t => t.Text == "atual" && t.Classes.Contains("status"));
        var list = card.GetVisualDescendants().OfType<ListBox>().Single();
        list.ScrollIntoView(19);
        AppHarness.Pump();
        var last = list.ContainerFromIndex(19)!;
        Assert.Equal(Place(last, app), ViewChecks.VisibleBounds(last));
    });

    [Theory]
    [InlineData(false, "accent")]
    [InlineData(true, "danger")]
    public Task ConfirmDialogHasBothAnswers(bool destructive, string style) => Ui.Run(async () =>
    {
        using var app = new AppHarness();
        var answer = app.Get<ShellServices>().ConfirmAsync("Remover?", "Os arquivos vão para a Lixeira.", "Remover", destructive);
        AppHarness.Pump();
        var dialog = Assert.IsType<ConfirmDialogViewModel>(app.Get<ShellServices>().Dialog);
        AssertReachable(app, dialog.ConfirmCommand, dialog.CancelCommand);

        var confirm = ButtonWith(app, "Remover");
        Assert.Contains(style, confirm.Classes);
        Click(app, confirm);

        Assert.True(await answer);
        Assert.Null(app.Get<ShellServices>().Dialog);
    });

    [Fact]
    public Task DialogsAreSolidCards() => Ui.Run(() =>
    {
        foreach (var theme in new[] { AppTheme.Light, AppTheme.Dark })
        {
            using var app = new AppHarness(theme: theme);
            _ = app.Get<ShellServices>().ConfirmAsync("Desfazer?", "3 arquivo(s) voltarão aos nomes anteriores.", "Desfazer");
            AppHarness.Pump();

            var card = Assert.IsType<Border>(Card(app));
            Assert.Equal(new CornerRadius(22), card.CornerRadius);
            Assert.Equal(255, Assert.IsType<ISolidColorBrush>(card.Background, exactMatch: false).Color.A);
            Assert.Empty(card.GetVisualDescendants().OfType<GlassPanel>());
            Assert.Empty(ViewChecks.Unreadable(app.Window, Texts(card).Where(t => t.FindAncestorOfType<Button>() is null)));
        }
    });

    [Fact]
    public Task EscClosesEachDialog() => Ui.Run(async () =>
    {
        using var app = new AppHarness();
        var shell = app.Get<ShellServices>();

        var answer = shell.ConfirmAsync("Remover?", "Os arquivos vão para a Lixeira.", "Remover", destructive: true);
        AppHarness.Pump();
        app.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        AppHarness.Pump();
        Assert.Null(shell.Dialog);
        Assert.False(await answer);

        var match = await SampleLibrary.OpenMatchAsync(app);
        Card(app).GetVisualDescendants().OfType<TextBox>().First().Focus();
        app.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        AppHarness.Pump();
        Assert.Null(shell.Dialog);
        Assert.Null(await match.Completion);
    });

    [Fact]
    public Task ToastCommandsAreReachable() => Ui.Run(() =>
    {
        using var app = new AppHarness();
        var undone = false;
        app.Get<ShellServices>().ShowToast("3 arquivo(s) renomeado(s).", actionText: "Desfazer", action: () => { undone = true; return Task.CompletedTask; });
        AppHarness.Pump();
        var toast = app.Get<ShellServices>().Toast!;

        AssertReachable(app, toast.RunActionCommand, toast.DismissCommand);
        Assert.Empty(ViewChecks.IconButtonsWithoutName(app.Window.FindControl<Border>("ToastCard")!));
        Click(app, ButtonWith(app, "Desfazer"));

        Assert.True(undone);
        Assert.Null(app.Get<ShellServices>().Toast);
    });

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task ToastStaysAboveTheBottomBarAndBesideTheMenu(int width, int height) => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenSubtitlesAsync(new FakeSubtitleProvider("OpenSubtitles") { RemainingDownloads = 18 }, width, height);
        await app.Get<OrganizeViewModel>().AnalyzeCommand.ExecuteAsync(null);
        app.Get<ShellServices>().ShowToast("Desfeito com 3 erro(s). Primeiro erro: não foi possível mover o arquivo porque ele está aberto em outro programa.",
            isError: true, actionText: "Tentar de novo", action: () => Task.CompletedTask);

        foreach (var page in Enum.GetValues<Page>())
        {
            app.Go(page);
            AppHarness.Pump();
            var toast = app.Window.FindControl<Border>("ToastCard")!;
            var place = Place(toast, app);
            Assert.Equal(place, ViewChecks.VisibleBounds(toast));
            Assert.InRange(place.Left, 232, width);
            Assert.InRange(place.Right, 232, width - 20);
            Assert.All(toast.GetVisualDescendants().OfType<Control>().Where(c => c is Button or TextBlock), c => Assert.True(place.Contains(Place(c, app))));
            var bars = app.Window.GetVisualDescendants().OfType<GlassPanel>().Where(g => g.Kind == GlassKind.BottomBar && g.IsEffectivelyVisible).ToList();
            Assert.Equal(page is Page.Organize or Page.Subtitles ? 1 : 0, bars.Count);
            Assert.All(bars, bar => Assert.InRange(Place(bar, app).Top - place.Bottom, 6, 60));
        }
    });

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task NothingGoesUnderTheMenu(int width, int height) => Ui.Run(() =>
    {
        foreach (var open in new[] { OpenHistory, OpenOnboarding })
        {
            using var app = open(width, height, AppTheme.Light);
            var host = app.Window.FindControl<ContentControl>("PageHost")!;

            Assert.NotEmpty(ViewChecks.Inside(new Rect(app.Window.Bounds.Size), host));
            Assert.Empty(ViewChecks.Inside(new Rect(0, 0, 232, height), host));
            Assert.Empty(ViewChecks.IconButtonsWithoutName(host));
            Assert.All(Texts(host).Where(t => t.Text is { Length: > 0 }), t => Assert.InRange(Place(t, app).Right, 232, width - 24));
        }
    });

    internal static AppHarness OpenHistory(int width = 1280, int height = 820, AppTheme theme = AppTheme.Light)
    {
        var app = new AppHarness(width: width, height: height, theme: theme);
        SampleLibrary.SaveHistory(app);
        app.Go(Page.History);
        return app;
    }

    internal static AppHarness OpenOnboarding(int width = 1280, int height = 820, AppTheme theme = AppTheme.Light) =>
        new(width: width, height: height, theme: theme, settings: s => s.TmdbApiKey = null);

    private static void AssertReachable(AppHarness app, params ICommand[] commands) =>
        Assert.Empty(commands.Except(ViewChecks.Commands(app.Window)));

    private static Border Card(AppHarness app) => app.Window.FindControl<Border>("DialogCard")!;

    private static List<TextBlock> Texts(Visual root) => [.. root.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible)];

    private static List<SelectableTextBlock> Files(AppHarness app) => [.. Texts(app.Window).OfType<SelectableTextBlock>()];

    private static Button ButtonWith(AppHarness app, string text) =>
        app.Window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Texts(b).Any(t => t.Text == text));

    private static Rect Place(Visual visual, AppHarness app) => new(visual.TranslatePoint(default, app.Window)!.Value, visual.Bounds.Size);

    private static void Click(AppHarness app, Control control)
    {
        var at = Place(control, app).Center;
        app.Window.MouseDown(at, MouseButton.Left);
        app.Window.MouseUp(at, MouseButton.Left);
        AppHarness.Pump();
    }
}
