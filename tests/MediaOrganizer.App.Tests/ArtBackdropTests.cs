using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.App.ViewModels;

namespace MediaOrganizer.App.Tests;

public sealed class ArtBackdropTests
{
    [Theory]
    [InlineData("Light", true)]
    [InlineData("Dark", true)]
    [InlineData("Light", false)]
    [InlineData("Dark", false)]
    public Task WhiteTextIsReadableOverTheHeader(string theme, bool withImage) => Ui.Run(async () =>
    {
        var window = await ShowAsync(ArtLayout.Header, theme, withImage);

        foreach (var y in new[] { 20, 100, 200, 279 })
            Assert.True(Wcag.Contrast(Colors.White, Pixels.At(window, new Point(640, y))) >= 4.5, $"y = {y}");
        window.Close();
    });

    [Theory]
    [InlineData("Light", 900)]
    [InlineData("Dark", 900)]
    [InlineData("Light", 0)]
    public Task WhiteTextIsReadableOverTheSeries(string theme, double textRight) => Ui.Run(async () =>
    {
        var window = await ShowAsync(ArtLayout.Series, theme, withImage: true, textRight);

        foreach (var x in new[] { 260, 576, Math.Max(textRight, 576) })
            foreach (var y in new[] { 100, 250, 300 })
                Assert.True(Wcag.Contrast(Colors.White, Pixels.At(window, new Point(x, y))) >= 4.5, $"({x}, {y})");
        window.Close();
    });

    [Theory]
    [InlineData(ArtLayout.Header, "Light", 270, 440)]
    [InlineData(ArtLayout.Header, "Dark", 270, 440)]
    [InlineData(ArtLayout.Series, "Light", 290, 580)]
    [InlineData(ArtLayout.Series, "Dark", 290, 580)]
    public Task FadesIntoThePageWithoutALine(ArtLayout layout, string theme, int from, int to) => Ui.Run(async () =>
    {
        var window = await ShowAsync(layout, theme, withImage: true);
        foreach (var scale in new[] { 1, 1.25, 1.5, 2 })
        {
            window.SetRenderScaling(scale);
            var pixels = Pixels.Of(window);

            for (var y = from; y < to; y++)
                Assert.True(Pixels.Distance(pixels[640, y], pixels[640, y + 1]) <= 6, $"degrau em y = {y}, escala {scale}");
            Assert.Equal(pixels[640, 700], pixels[640, to]);
        }
        window.Close();
    });

    [Fact]
    public Task PageWithoutArtHasNoBackdrop() => Ui.Run(async () =>
    {
        var window = await ShowAsync(ArtLayout.None, "Light", withImage: true);

        Assert.Equal(Pixels.At(window, new Point(640, 700)), Pixels.At(window, new Point(640, 5)));
        window.Close();
    });

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public Task MenuReflectsThePosters(string theme) => Ui.Run(() =>
    {
        using var red = Solid(Colors.Red);
        using var blue = Solid(Colors.Blue);
        var plain = Pixels.Of(ShowMenu(theme));
        var tinted = Pixels.Of(ShowMenu(theme, red, blue));

        var top = tinted[116, 315];
        Assert.True(top.R > top.B + 25, $"em cima: {top}");
        var bottom = tinted[116, 730];
        Assert.True(bottom.B > bottom.R + 25, $"embaixo: {bottom}");
        Assert.True(Pixels.Distance(plain[116, 40], tinted[116, 40]) < 12, "o topo do menu fica quase sem cor");
        // Nada vaza para fora do contorno do menu.
        foreach (var outside in new[] { new Rect(0, 0, 10, 820), new Rect(222, 0, 100, 820), new Rect(0, 0, 300, 10), new Rect(0, 810, 300, 10) })
            Assert.Equal(plain.Area(outside), tinted.Area(outside));
        Assert.Equal(plain[12, 808], tinted[12, 808]); // canto arredondado
    });

    [Fact]
    public Task ReflectionDoesNotDrawALineAroundTheCorners() => Ui.Run(() =>
    {
        using var black = Solid(Colors.Black);
        var pixels = Pixels.Of(ShowMenu("Light", black, black));

        var inside = pixels[116, 800].R;
        for (var x = 10; x < 36; x++)
            for (var y = 784; y < 810; y++)
                Assert.True(pixels[x, y].R >= inside - 8, $"({x}, {y}): {pixels[x, y]}, dentro {inside}");
    });

    [Fact]
    public Task OnePosterReachesTheEndOfTheMenu() => Ui.Run(() =>
    {
        using var red = Solid(Colors.Red);
        var pixels = Pixels.Of(ShowMenu("Light", red));

        Assert.True(pixels[116, 730].R > pixels[116, 730].B + 25);
    });

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public Task MenuTextIsReadableOverAnyPoster(string theme) => Ui.Run(() =>
    {
        foreach (var color in new[] { Colors.White, Colors.Black, Colors.Red, Colors.Yellow, Colors.Blue })
        {
            using var poster = Solid(color);
            var window = ShowMenu(theme, poster, poster);
            Application.Current!.TryGetResource("TextBrush", window.ActualThemeVariant, out var text);

            Assert.True(Wcag.Contrast(((ISolidColorBrush)text!).Color, Pixels.At(window, new Point(116, 315))) >= 4.5, $"{color}");
            window.Close();
        }
    });

    [Fact]
    public Task WithoutPostersTheMenuIsPlainGlass() => Ui.Run(() =>
    {
        var plain = Pixels.Of(ShowMenu("Dark", reflection: false));
        var empty = Pixels.Of(ShowMenu("Dark"));

        Assert.Equal(plain.Area(new Rect(0, 0, 300, 820)), empty.Area(new Rect(0, 0, 300, 820)));
    });

    private static async Task<Window> ShowAsync(ArtLayout layout, string theme, bool withImage, double textRight = 0)
    {
        var backdrop = new ArtBackdrop
        {
            ArtLayout = layout,
            TextRight = textRight,
            Source = withImage ? Solid(Colors.White, 1280, 720) : null,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var window = Show(theme, backdrop);
        await Task.Delay(300, TestContext.Current.CancellationToken); // termina a troca suave de imagem
        AppHarness.Pump();
        return window;
    }

    private static Window ShowMenu(string theme, params Bitmap[] posters) => ShowMenu(theme, true, posters);

    private static Window ShowMenu(string theme, bool reflection, params Bitmap[] posters)
    {
        var glass = new GlassPanel { Kind = GlassKind.Sidebar, Width = 212, Margin = new Thickness(10), CornerRadius = new CornerRadius(26), HorizontalAlignment = HorizontalAlignment.Left };
        return reflection
            ? Show(theme, new MenuReflection { Posters = posters, Width = 212, Margin = new Thickness(10), CornerRadius = new CornerRadius(26), HorizontalAlignment = HorizontalAlignment.Left }, glass)
            : Show(theme, glass);
    }

    private static Window Show(string theme, params Control[] controls)
    {
        Application.Current!.RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        var root = new Panel();
        root.Children.AddRange(controls);
        var window = new Window { Width = 1280, Height = 820, Content = root };
        window[!TemplatedBackground] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("AppBackgroundBrush");
        window.Show();
        AppHarness.Pump();
        return window;
    }

    private static AvaloniaProperty TemplatedBackground => Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty;

    private static Bitmap Solid(Color color, int width = 154, int height = 231)
    {
        using var stream = new MemoryStream(AppHarness.SolidImage(width, height, color));
        return new Bitmap(stream);
    }
}
