using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace MediaOrganizer.App.Controls;

/// <summary>Um título de uma linha que diminui até caber na largura. Se nem com 60% do tamanho couber, termina em reticências.</summary>
public sealed class HeroTitle : TextBlock
{
    private const double MinScale = 0.6;

    /// <summary>O tamanho quando há espaço.</summary>
    public static readonly StyledProperty<double> MaxFontSizeProperty = AvaloniaProperty.Register<HeroTitle, double>(nameof(MaxFontSize), 56);

    /// <summary>Espaço entre as letras, como fração do tamanho da letra.</summary>
    public static readonly StyledProperty<double> TrackingProperty = AvaloniaProperty.Register<HeroTitle, double>(nameof(Tracking));

    static HeroTitle() => AffectsMeasure<HeroTitle>(MaxFontSizeProperty, TrackingProperty);

    public double MaxFontSize
    {
        get => GetValue(MaxFontSizeProperty);
        set => SetValue(MaxFontSizeProperty, value);
    }

    public double Tracking
    {
        get => GetValue(TrackingProperty);
        set => SetValue(TrackingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var scale = 1.0;
        if (!string.IsNullOrEmpty(Text) && double.IsFinite(availableSize.Width))
        {
            using var full = new TextLayout(Text, new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), MaxFontSize, null, letterSpacing: MaxFontSize * Tracking);
            // Em passos de 1%, arredondando para baixo, para a linha caber com folga.
            scale = Math.Clamp(Math.Floor(100 * availableSize.Width / full.WidthIncludingTrailingWhitespace) / 100, MinScale, 1);
        }
        FontSize = MaxFontSize * scale;
        LetterSpacing = FontSize * Tracking;
        return base.MeasureOverride(availableSize);
    }
}
