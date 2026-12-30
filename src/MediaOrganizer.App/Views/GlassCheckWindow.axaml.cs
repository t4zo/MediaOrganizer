using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Rendering;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.Services;
using MediaOrganizer.Core.State;

namespace MediaOrganizer.App.Views;

/// <summary>Janela temporária (<c>--vidro</c>) para conferir o vidro e a fluidez no computador do usuário.</summary>
internal sealed partial class GlassCheckWindow : Window
{
    private bool _open;

    public GlassCheckWindow()
    {
        InitializeComponent();
        for (var i = 0; i < 60; i++) Covers.Children.Add(Cover(i));
        RendererDiagnostics.DebugOverlays = RendererDebugOverlays.Fps;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _open = true;
        RequestAnimationFrame(Move);
    }

    protected override void OnClosed(EventArgs e)
    {
        _open = false;
        base.OnClosed(e);
    }

    /// <summary>Vai e volta nos dois sentidos, com períodos diferentes.</summary>
    private void Move(TimeSpan time)
    {
        if (!_open) return;
        var room = Scroll.Extent - Scroll.Viewport;
        Scroll.Offset = new Vector(Swing(time, 23) * room.Width, Swing(time, 17) * room.Height);
        RequestAnimationFrame(Move);
    }

    private static double Swing(TimeSpan time, double seconds) => (1 - Math.Cos(time.TotalSeconds * 2 * Math.PI / seconds)) / 2;

    private static Border Cover(int index)
    {
        var hue = index * 47 % 360;
        return new Border
        {
            Classes = { "cover" },
            Width = 220,
            Height = 330,
            Margin = new Thickness(8),
            CornerRadius = new CornerRadius(14),
            ClipToBounds = true,
            Background = new LinearGradientBrush
            {
                StartPoint = RelativePoint.TopLeft,
                EndPoint = RelativePoint.BottomRight,
                GradientStops = { new GradientStop(Hsl(hue, 0.55), 0), new GradientStop(Hsl(hue + 60, 0.2), 1) },
            },
            Child = new Panel
            {
                Children =
                {
                    new Border
                    {
                        Width = 120,
                        Height = 120,
                        CornerRadius = new CornerRadius(60),
                        Background = new SolidColorBrush(Hsl(hue + 180, 0.7)),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    new TextBlock
                    {
                        Text = $"Capa {index + 1}",
                        FontSize = 30,
                        FontWeight = FontWeight.Bold,
                        Foreground = Brushes.White,
                        Margin = new Thickness(16),
                        VerticalAlignment = VerticalAlignment.Bottom,
                    },
                },
            },
        };
    }

    private static Color Hsl(int hue, double lightness) => new HslColor(1, hue % 360, 0.65, lightness).ToRgb();

    private void OnLight(object? sender, RoutedEventArgs e) => AppThemes.Apply(AppTheme.Light);

    private void OnDark(object? sender, RoutedEventArgs e) => AppThemes.Apply(AppTheme.Dark);

    private void OnGlass(object? sender, RoutedEventArgs e) => SetSolid(null);

    private void OnSolid(object? sender, RoutedEventArgs e) => SetSolid(true);

    private void SetSolid(bool? solid)
    {
        GlassPanel.ForceSolid = solid;
        Content = null; // o vidro lê a escolha ao entrar na janela
        Content = Root;
    }
}
