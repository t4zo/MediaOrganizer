using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.Views;

namespace MediaOrganizer.App.Tests;

public sealed class GlassCheckTests
{
    [Fact]
    public Task ShowsTheThreeGlassesOverMovingCovers() => Ui.Run(async () =>
    {
        var window = Open();
        try
        {
            Assert.Equal(60, window.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("cover")));
            Assert.Equal([GlassKind.Controls, GlassKind.Sidebar, GlassKind.BottomBar], Glasses(window).Select(g => g.Kind).Order());
            Assert.All(Glasses(window), g => Assert.False(g.IsSolid));

            var scroll = window.GetVisualDescendants().OfType<ScrollViewer>().First();
            await AppHarness.WaitAsync(() => scroll.Offset.X > 1 && scroll.Offset.Y > 1);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task ButtonsSwitchGlassAndTheme() => Ui.Run(() =>
    {
        var window = Open();
        try
        {
            Click(window, "Sólido");
            Assert.Equal(3, Glasses(window).Count(g => g.IsSolid));
            Click(window, "Vidro");
            Assert.Equal(3, Glasses(window).Count(g => !g.IsSolid));

            Click(window, "Escuro");
            Assert.Equal(ThemeVariant.Dark, window.ActualThemeVariant);
            Click(window, "Claro");
            Assert.Equal(ThemeVariant.Light, window.ActualThemeVariant);
        }
        finally
        {
            window.Close();
            GlassPanel.ForceSolid = null;
        }
    });

    [Fact(Explicit = true)]
    public Task Photograph() => Ui.Run(() =>
    {
        var window = Open();
        AppHarness.Shot(window, "vidro-claro");
        Click(window, "Escuro");
        AppHarness.Shot(window, "vidro-escuro");
        window.Close();
    });

    private static GlassCheckWindow Open()
    {
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        var window = new GlassCheckWindow();
        window.Show();
        AppHarness.Pump();
        return window;
    }

    private static List<GlassPanel> Glasses(Window window) => [.. window.GetVisualDescendants().OfType<GlassPanel>()];

    private static void Click(Window window, string text)
    {
        window.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == text).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        AppHarness.Pump();
    }
}
