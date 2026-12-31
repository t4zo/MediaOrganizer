using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.Core.Metadata;
using Page = MediaOrganizer.App.Services.Page;

namespace MediaOrganizer.App.Tests;

/// <summary>Com um diálogo aberto, o teclado é dele; ao fechar, volta para onde estava.</summary>
public sealed class DialogFocusTests
{
    [Theory]
    [InlineData(false, "Renomear")]
    [InlineData(true, "Cancelar")] // Enter por reflexo não pode apagar nada
    public Task ConfirmationStartsOnTheSafeAnswer(bool destructive, string expected) => Ui.Run(async () =>
    {
        using var app = new AppHarness();

        var answer = Confirm(app, destructive);
        Assert.Equal(expected, (Focused(app) as Button)?.Content);
        Press(app, PhysicalKey.Enter);

        Assert.Equal(!destructive, await answer);
    });

    [Fact]
    public Task IdentifyStartsOnTheTitleReadyToRetype() => Ui.Run(async () =>
    {
        using var app = new AppHarness();
        var dialog = await SampleLibrary.OpenMatchAsync(app);

        var title = Assert.IsType<TextBox>(Focused(app));
        Assert.Equal(dialog.Query, title.Text);
        Assert.Equal(title.Text, title.SelectedText);
    });

    [Fact]
    public Task TabGoesAroundTheDialog() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        await SampleLibrary.OpenMatchAsync(app);

        foreach (var direction in new[] { RawInputModifiers.None, RawInputModifiers.Shift })
        {
            var seen = new List<object?>();
            for (var i = 0; i < 12; i++)
            {
                Press(app, PhysicalKey.Tab, direction);
                Assert.True(IsInDialog(app), $"Saiu do diálogo no Tab {i + 1}: {Focused(app)}");
                seen.Add(Focused(app));
            }
            Assert.InRange(seen.Distinct().Count(), 5, 11); // passou por tudo e recomeçou
        }
    });

    [Fact]
    public Task PageShortcutsWaitForTheDialog() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        app.Go(Page.Organize);
        var analysis = app.Get<OrganizeViewModel>().AnalyzeCommand.ExecutionTask;
        var answer = Confirm(app);

        Press(app, PhysicalKey.F5);
        Assert.Same(analysis, app.Get<OrganizeViewModel>().AnalyzeCommand.ExecutionTask);

        Press(app, PhysicalKey.Escape);
        Assert.False(await answer);
        Press(app, PhysicalKey.F5);
        Assert.NotSame(analysis, app.Get<OrganizeViewModel>().AnalyzeCommand.ExecutionTask);
        await app.Get<OrganizeViewModel>().AnalyzeCommand.ExecutionTask!;
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ClosingGivesTheFocusBack(bool keyboard) => Ui.Run(async () =>
    {
        using var app = await OpenSeriesAsync();
        var identify = Identify(app);
        identify.Focus(keyboard ? NavigationMethod.Tab : NavigationMethod.Pointer);
        Press(app, PhysicalKey.Space);
        await AppHarness.WaitAsync(() => IsInDialog(app));

        Press(app, PhysicalKey.Escape);

        Assert.Same(identify, Focused(app));
        Assert.Equal(keyboard, identify.Classes.Contains(":focus-visible"));
    });

    [Fact]
    public Task FocusWaitsForTheButtonThatIsStillWorking() => Ui.Run(async () =>
    {
        using var app = await OpenSeriesAsync();
        var identify = Identify(app);
        identify.Focus(NavigationMethod.Tab);
        Press(app, PhysicalKey.Space);
        var dialog = Assert.IsType<MatchDialogViewModel>(app.Get<ShellServices>().Dialog);
        await AppHarness.WaitAsync(() => dialog.Selected is not null);

        app.Net.HoldTmdb = new TaskCompletionSource();
        app.Net.HoldTmdbPath = "/season/";
        app.Get<MetadataCache>().Clear(); // para a série precisar da rede
        _ = dialog.ConfirmCommand.ExecuteAsync(null);
        await AppHarness.WaitAsync(() => app.Get<ShellServices>().Dialog is null);
        Assert.False(identify.IsEffectivelyEnabled);
        Assert.Null(Focused(app));

        app.Net.HoldTmdb.SetResult();
        await AppHarness.WaitAsync(() => Focused(app) == identify);
    });

    [Fact]
    public Task ClickingOutsideKeepsTheFocusInside() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        _ = Confirm(app);
        var focused = Focused(app);

        app.Window.MouseDown(new Avalonia.Point(300, 60), MouseButton.Left);
        app.Window.MouseUp(new Avalonia.Point(300, 60), MouseButton.Left);
        AppHarness.Pump();

        Assert.NotNull(app.Get<ShellServices>().Dialog);
        Assert.Same(focused, Focused(app));
    });

    [Fact]
    public Task FocusStaysInTheDialogWhenItsButtonIsBusy() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        var dialog = await SampleLibrary.OpenMatchAsync(app);
        dialog.Query = "Outra série";
        var search = Card(app).GetVisualDescendants().OfType<Button>().Single(b => b.Command == dialog.SearchCommand);
        app.Net.HoldTmdb = new TaskCompletionSource();
        search.Focus(NavigationMethod.Tab);
        Press(app, PhysicalKey.Space);
        Assert.False(search.IsEffectivelyEnabled);

        Assert.True(IsInDialog(app));

        app.Net.HoldTmdb.SetResult();
        await AppHarness.WaitAsync(() => !dialog.IsSearching);
    });

    private static async Task<AppHarness> OpenSeriesAsync()
    {
        var app = await SampleLibrary.OpenCollectionAsync(3, 0);
        app.Get<CollectionViewModel>().OpenCommand.Execute(app.Get<CollectionViewModel>().Series[0]);
        AppHarness.Pump();
        return app;
    }

    private static Button Identify(AppHarness app) => app.Window.GetVisualDescendants().OfType<Button>()
        .Single(b => b.IsEffectivelyVisible && b.Command == app.Get<CollectionViewModel>().OpenSeries!.IdentifyCommand);

    private static Task<bool> Confirm(AppHarness app, bool destructive = false)
    {
        var answer = app.Get<ShellServices>().ConfirmAsync("Aplicar?", "3 arquivos.", "Renomear", destructive);
        AppHarness.Pump();
        return answer;
    }

    private static Border Card(AppHarness app) => app.Window.FindControl<Border>("DialogCard")!;

    private static IInputElement? Focused(AppHarness app) => app.Window.FocusManager!.GetFocusedElement();

    private static bool IsInDialog(AppHarness app) => Focused(app) is Control focused && Card(app).IsVisualAncestorOf(focused);

    private static void Press(AppHarness app, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        app.Window.KeyPressQwerty(key, modifiers);
        app.Window.KeyReleaseQwerty(key, modifiers);
        AppHarness.Pump();
    }
}
