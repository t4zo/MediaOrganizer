using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Tests.Support;

namespace MediaOrganizer.App.Tests;

public sealed class GlassPanelTests
{
    // Painel de 200×80 em (100, 100); listras de 20 px por trás.
    private static readonly Rect Panel = new(100, 100, 200, 80);

    [Fact]
    public Task Blurs() => Ui.Run(() =>
    {
        var pixels = Pixels.Of(Show(Stripes()));

        Assert.True(Variation(pixels, y: 140) < 0.35 * Variation(pixels, y: 40),
            $"dentro {Variation(pixels, 140):0}, fora {Variation(pixels, 40):0}");
    });

    [Fact]
    public Task HasRoundCornersWithoutAStep() => Ui.Run(() =>
    {
        var pixels = Pixels.Of(Show(new Border { Background = Brushes.Gold }));

        // Fora do canto arredondado só existe a sombra, que é suave.
        Assert.True(Pixels.Distance(pixels[102, 177], pixels[102, 184]) < 24);
        Assert.True(Pixels.Distance(pixels[102, 103], pixels[140, 140]) > 40, "o canto deveria ser recortado");
    });

    [Fact]
    public Task HasAShadow() => Ui.Run(() =>
    {
        var pixels = Pixels.Of(Show(new Border { Background = Brushes.White }));

        Assert.True(pixels[200, 186].R < pixels[200, 250].R - 4);
    });

    [Fact]
    public Task RedrawsWhenContentScrolls() => Ui.Run(() =>
    {
        var scrolled = Show(Stripes());
        Pixels.Of(scrolled);
        Scroll(scrolled, 333);
        var fresh = Show(Stripes(), offset: 333);

        Assert.Equal(Pixels.Of(fresh).Area(new Rect(0, 0, 400, 300)), Pixels.Of(scrolled).Area(new Rect(0, 0, 400, 300)));
    });

    [Theory]
    [InlineData(GlassKind.Sidebar, "Light", "#BFFFFFFF")]
    [InlineData(GlassKind.Controls, "Light", "#A8FFFFFF")]
    [InlineData(GlassKind.BottomBar, "Light", "#C2FFFFFF")]
    [InlineData(GlassKind.Sidebar, "Dark", "#9415181C")]
    [InlineData(GlassKind.Controls, "Dark", "#9E15181C")]
    [InlineData(GlassKind.BottomBar, "Dark", "#B81C1E22")]
    public Task HasTheColorOfItsKind(GlassKind kind, string theme, string tint) => Ui.Run(() =>
    {
        var behind = Color.Parse("#B04030");
        var window = Show(new Border { Background = new SolidColorBrush(behind) }, kind, theme);

        var expected = Wcag.Over(Color.Parse(tint), behind);

        Assert.True(Pixels.Distance(expected, Pixels.At(window, Panel.Center)) < 3);
    });

    [Theory]
    [InlineData(GlassKind.Sidebar, "Light", "#FFFFFF")]
    [InlineData(GlassKind.Controls, "Dark", "#15181C")]
    [InlineData(GlassKind.BottomBar, "Dark", "#1C1E22")]
    public Task IsSolidInHighContrast(GlassKind kind, string theme, string color) => Ui.Run(() =>
    {
        GlassPanel.ForceSolid = true;
        try
        {
            var window = Show(Stripes(), kind, theme);

            Assert.True(((GlassPanel)((Panel)window.Content!).Children[1]).IsSolid);
            Assert.Equal(Color.Parse(color), Pixels.At(window, Panel.Center));
            Assert.Equal(Color.Parse(color), Pixels.At(window, new Point(Panel.X + 40, Panel.Y + 40)));
        }
        finally
        {
            GlassPanel.ForceSolid = null;
        }
    });

    private static ScrollViewer Stripes()
    {
        var stripes = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < 80; i++)
            stripes.Children.Add(new Border { Width = 20, Height = 300, Background = i % 2 == 0 ? Brushes.DarkRed : Brushes.Gold });
        return new ScrollViewer { Content = stripes, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden };
    }

    private static Window Show(Control behind, GlassKind kind = GlassKind.Controls, string theme = "Light", double offset = 0)
    {
        var glass = new GlassPanel
        {
            Kind = kind,
            Width = Panel.Width,
            Height = Panel.Height,
            Margin = new Thickness(Panel.X, Panel.Y, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var window = new Window
        {
            Width = 400,
            Height = 300,
            RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = new Panel { Children = { behind, glass } },
        };
        window.Show();
        if (offset > 0) Scroll(window, offset);
        return window;
    }

    private static void Scroll(Window window, double offset)
    {
        AppHarness.Pump();
        ((ScrollViewer)((Panel)window.Content!).Children[0]).Offset = new Vector(offset, 0);
    }

    /// <summary>Diferença entre o ponto mais claro e o mais escuro de uma linha, na largura do painel.</summary>
    private static double Variation(Pixels pixels, double y)
    {
        var greens = Enumerable.Range((int)Panel.X + 30, (int)Panel.Width - 60).Select(x => (double)pixels[x, y].G).ToList();
        return greens.Max() - greens.Min();
    }
}
