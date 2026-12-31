using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.Core.State;
using Page = MediaOrganizer.App.Services.Page;

namespace MediaOrganizer.App.Tests;

public sealed class ShellTests
{
    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task NoContentGoesUnderTheMenu(int width, int height) => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync(width, height);
        var host = app.Window.FindControl<ContentControl>("PageHost")!;

        foreach (var page in Enum.GetValues<Page>())
        {
            app.Go(page);
            Assert.NotEmpty(ViewChecks.Inside(new Rect(app.Window.Bounds.Size), host));
            Assert.Empty(ViewChecks.Inside(new Rect(0, 0, 232, app.Window.Bounds.Height), host));
        }
    });

    /// <summary>As telas são recriadas a cada troca de página: a que saiu não pode ficar na memória.</summary>
    [Fact]
    public Task PagesLeftBehindAreReleased() => Ui.Run(async () =>
    {
        using var app = await SampleLibrary.OpenAsync();
        var host = app.Window.FindControl<ContentControl>("PageHost")!;
        var left = new List<(Page Page, WeakReference View)>();
        for (var i = 0; i < 3; i++)
        {
            foreach (var page in Enum.GetValues<Page>()) Visit(app, host, page, left);
        }
        app.Go(Page.History);
        app.Go(Page.Settings);

        await AppHarness.WaitAsync(() =>
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            return Alive().Length == 0;
        }, () => $"Continuam na memória: {string.Join(", ", Alive())}");

        Page[] Alive() => [.. left.SkipLast(5).Where(l => l.View.IsAlive).Select(l => l.Page)];
    });

    [MethodImpl(MethodImplOptions.NoInlining)] // para a tela não ficar numa variável do teste
    private static void Visit(AppHarness app, ContentControl host, Page page, List<(Page, WeakReference)> left)
    {
        app.Go(page);
        left.Add((page, new WeakReference(host.GetVisualDescendants().OfType<UserControl>().First())));
    }

    [Fact]
    public Task MenuFloatsAwayFromTheEdges() => Ui.Run(() =>
    {
        using var app = new AppHarness();

        var menu = app.Window.GetVisualDescendants().OfType<GlassPanel>().Single(g => g.Kind == GlassKind.Sidebar);

        Assert.Equal(new Rect(10, 10, 212, 800), ViewChecks.VisibleBounds(menu));
        Assert.All(menu.GetVisualDescendants().OfType<ListBoxItem>(), i => Assert.Equal(40, i.Bounds.Height));
    });

    [Fact]
    public Task OnboardingHasNoNavigation() => Ui.Run(() =>
    {
        using var app = new AppHarness(settings: s => s.TmdbApiKey = null);

        Assert.True(app.Shell.IsOnboarding);
        Assert.DoesNotContain(app.Window.GetVisualDescendants().OfType<ListBox>(), l => l.Classes.Contains("nav") && l.IsEffectivelyVisible);
    });

    [Fact]
    public Task ThemeChoiceAppliesAndIsSavedAtOnce() => Ui.Run(() =>
    {
        using var app = new AppHarness();
        app.Go(Page.Settings);
        var settings = app.Get<SettingsViewModel>();
        Assert.Equal("Claro", SettingsViewModel.ThemeOptions[settings.ThemeIndex].Name);

        settings.ThemeIndex = 2;

        Assert.Equal(ThemeVariant.Dark, app.Window.ActualThemeVariant);
        Assert.Equal(AppTheme.Dark, new SettingsStore(app.Library.Data).Current.Theme);
    });

    [Fact]
    public Task OpeningSettingsDoesNotWriteThem() => Ui.Run(() =>
    {
        using var app = new AppHarness(theme: AppTheme.Dark);
        File.Delete(app.Library.Data.SettingsFile);

        app.Go(Page.Settings);

        Assert.Equal(2, app.Get<SettingsViewModel>().ThemeIndex);
        Assert.False(File.Exists(app.Library.Data.SettingsFile));
    });

    [Fact]
    public Task SavedThemeIsAppliedAtStartup() => Ui.Run(() =>
    {
        using var app = new AppHarness(theme: AppTheme.Dark);

        Assert.Equal(ThemeVariant.Dark, app.Window.ActualThemeVariant);
    });
}
