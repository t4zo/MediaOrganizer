using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace MediaOrganizer.App.Controls;

/// <summary>
/// Cores das primeiras capas atrás do vidro do menu, na altura das prateleiras delas. É parado e recortado no contorno
/// do menu, então cada capa é reduzida a poucos pixels e ampliada: o borrão não custa nada por quadro.
/// </summary>
public sealed class MenuReflection : Control
{
    public static readonly StyledProperty<IReadOnlyList<Bitmap>?> PostersProperty =
        AvaloniaProperty.Register<MenuReflection, IReadOnlyList<Bitmap>?>(nameof(Posters));

    public static readonly StyledProperty<IBrush?> VeilProperty = AvaloniaProperty.Register<MenuReflection, IBrush?>(nameof(Veil));

    public static readonly StyledProperty<CornerRadius> CornerRadiusProperty = Border.CornerRadiusProperty.AddOwner<MenuReflection>();

    private static readonly PixelSize BlurSize = new(6, 9);

    // Medidas a partir do topo do menu, que fica a 10 px do topo da janela.
    private const double FirstTop = 120, FirstBottom = 490, SecondTop = 560, SecondBottom = 880, Fade = 60;

    private List<Bitmap> _blurred = [];

    static MenuReflection() => AffectsRender<MenuReflection>(VeilProperty, CornerRadiusProperty);

    public MenuReflection() => IsHitTestVisible = false;

    public IReadOnlyList<Bitmap>? Posters
    {
        get => GetValue(PostersProperty);
        set => SetValue(PostersProperty, value);
    }

    /// <summary>Escurece o reflexo, para o texto do menu continuar legível sobre capas claras.</summary>
    public IBrush? Veil
    {
        get => GetValue(VeilProperty);
        set => SetValue(VeilProperty, value);
    }

    public CornerRadius CornerRadius
    {
        get => GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (_blurred.Count == 0) return;
        // 1 px para dentro: na borda o vidro cobre só parte do pixel, e o reflexo apareceria cru ali.
        var outline = new RoundedRect(new Rect(Bounds.Size), CornerRadius).Deflate(1, 1);
        using (context.PushClip(outline))
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
        {
            Draw(context, _blurred[0], FirstTop, _blurred.Count == 1 ? Bounds.Height : FirstBottom);
            if (_blurred.Count > 1) Draw(context, _blurred[1], SecondTop, SecondBottom);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != PostersProperty) return;
        _blurred = [.. (Posters ?? []).Take(2).Select(p => p.CreateScaledBitmap(BlurSize, BitmapInterpolationMode.HighQuality))];
        InvalidateVisual();
    }

    private void Draw(DrawingContext context, Bitmap poster, double top, double bottom)
    {
        if (bottom - top <= 2 * Fade) return;
        var area = new Rect(0, top, Bounds.Width, bottom - top);
        using (context.PushOpacityMask(FadingEnds(area.Height), area))
        {
            context.DrawImage(poster, area);
            if (Veil is { } veil) context.FillRectangle(veil, area);
        }
    }

    private static LinearGradientBrush FadingEnds(double height) => new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Colors.Transparent, 0),
            new GradientStop(Colors.Black, Fade / height),
            new GradientStop(Colors.Black, 1 - Fade / height),
            new GradientStop(Colors.Transparent, 1),
        },
    };
}
