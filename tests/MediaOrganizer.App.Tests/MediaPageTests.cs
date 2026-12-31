using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Tests.Support;

namespace MediaOrganizer.App.Tests;

public sealed class MediaPageTests
{
    [Theory]
    [InlineData(1280, 820, 300)]
    [InlineData(1100, 700, 300)]
    [InlineData(980, 620, 240)]
    public Task ColumnsFollowTheWindow(int width, int height, double list) => Ui.Run(() =>
    {
        var (window, page) = Show(width, height);

        Assert.Equal(new Rect(256, 18, width - 256 - 24, 40), Place(page.Toolbar, window));
        Assert.Equal(new Rect(256, 72, width - 256 - 24, 40), Place(page.LibraryBar, window));
        Assert.Equal(new Rect(256, 126, list, 40), Place(page.ListTools, window));
        Assert.Equal(new Point(256, 180), Place(page.List, window).Position);
        Assert.Equal(list, Place(page.List, window).Width);
        var body = Place(page.Body, window);
        Assert.Equal(new Rect(256 + list + 24, 268, width - 24 - (256 + list + 24), body.Height), body);
        var bar = page.GetVisualDescendants().OfType<GlassPanel>().Single(g => g.Kind == GlassKind.BottomBar);
        Assert.Equal(new Rect(256, height - 14 - 62, width - 256 - 24, 62), Place(bar, window));
        window.Close();
    });

    [Theory]
    [InlineData(1280, 820)]
    [InlineData(980, 620)]
    public Task HeroStaysOverTheArt(int width, int height) => Ui.Run(() =>
    {
        var (window, page) = Show(width, height);

        Assert.InRange(Place(page.Hero, window).Bottom, 200, 280);
        Assert.InRange(Place(page.HeroActions, window).Bottom, 200, 280);
        Assert.True(Place(page.Hero, window).Right <= Place(page.HeroActions, window).Left);
        window.Close();
    });

    [Fact]
    public Task OnlyWhatIsOverTheArtIsDark() => Ui.Run(() =>
    {
        var (window, page) = Show();

        foreach (var over in new[] { page.Toolbar, page.LibraryBar, page.ListTools, page.Hero, page.HeroActions })
        {
            Assert.Equal(ThemeVariant.Dark, ((Control)over!).ActualThemeVariant);
            Assert.Equal(Colors.White, Foreground(over).R > 240 ? Colors.White : Foreground(over));
        }
        foreach (var below in new[] { page.List, page.Notices, page.Body, page.BottomBar })
        {
            Assert.Equal(ThemeVariant.Light, ((Control)below!).ActualThemeVariant);
            Assert.True(Foreground(below).R < 60);
        }
        window.Close();
    });

    [Fact]
    public Task WithoutResultsShowsTheEmptyMessage() => Ui.Run(() =>
    {
        var (window, page) = Show();
        Assert.False(Visible(page.Empty));

        page.HasResults = false;
        AppHarness.Pump();

        foreach (var hidden in new[] { page.ListTools, page.List, page.Hero, page.HeroActions, page.Body, page.BottomBar })
            Assert.False(Visible(hidden));
        foreach (var visible in new[] { page.Toolbar, page.LibraryBar, page.Notices, page.Empty })
            Assert.True(Visible(visible));
        Assert.Equal(1000, Place(page.Notices, window).Width);
        Assert.Equal(1000, Place(page.Empty, window).Width);
        Assert.True(Place(page.Empty, window).Top >= Place(page.Notices, window).Bottom);
        window.Close();
    });

    [Fact]
    public Task PageWithoutBottomBarShowsNoEmptyGlass() => Ui.Run(() =>
    {
        var (window, page) = Show();

        page.BottomBar = null;
        AppHarness.Pump();

        Assert.DoesNotContain(page.GetVisualDescendants().OfType<GlassPanel>(), g => g.IsEffectivelyVisible);
        window.Close();
    });

    /// <summary>A barra cresce para cima com o conteúdo, e a folga do fim das linhas acompanha.</summary>
    [Fact]
    public Task BottomBarGrowsWithItsContent() => Ui.Run(() =>
    {
        var (window, page) = Show();
        var rows = new StackPanel { Children = { new Border { Height = 2000 } } };
        page.Body = new ScrollViewer { Content = rows };
        MediaPage.SetHasEndRoom(rows, true);
        page.BottomBar = new Border { Height = 100 };
        AppHarness.Pump();
        AppHarness.Pump();

        var bar = Place(page.GetVisualDescendants().OfType<GlassPanel>().Single(g => g.Kind == GlassKind.BottomBar), window);
        Assert.InRange(bar.Height, 100, 120);
        Assert.Equal(820 - 14, bar.Bottom);
        ((ScrollViewer)page.Body).ScrollToEnd();
        AppHarness.Pump();
        Assert.InRange(bar.Top - Place(rows, window).Bottom, 0, 20);
        window.Close();
    });

    private static (Window Window, MediaPage Page) Show(int width = 1280, int height = 820)
    {
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        static TextBlock Slot(double height = double.NaN) => new() { Text = "texto", Height = height };
        var page = new MediaPage
        {
            Margin = new Thickness(232, 0, 0, 0),
            HasResults = true,
            Toolbar = Slot(), LibraryBar = Slot(), ListTools = Slot(), List = Slot(300), Hero = Slot(60), HeroActions = Slot(40),
            Body = Slot(300), BottomBar = Slot(), Empty = Slot(200), Notices = Slot(0),
        };
        var window = new Window { Width = width, Height = height, Content = page };
        window.Show();
        AppHarness.Pump();
        return (window, page);
    }

    /// <summary>O conteúdo de um lugar escondido nem chega a entrar na janela.</summary>
    private static bool Visible(object? slot) => slot is Control control && control.IsAttachedToVisualTree() && control.IsEffectivelyVisible;

    private static Color Foreground(object? slot) => Assert.IsType<ISolidColorBrush>(((TextBlock)slot!).Foreground, exactMatch: false).Color;

    private static Rect Place(object? control, Visual window) =>
        new(((Control)control!).TranslatePoint(default, window)!.Value, ((Control)control!).Bounds.Size);
}
