using Avalonia.Media;

namespace MediaOrganizer.App.Tests.Support;

/// <summary>Contraste entre cores, pela fórmula da WCAG 2.</summary>
internal static class Wcag
{
    public const double MinimumForText = 4.5;

    /// <summary>Cor que se vê quando <paramref name="top"/>, talvez translúcida, fica sobre <paramref name="bottom"/>, opaca.</summary>
    public static Color Over(Color top, Color bottom)
    {
        var alpha = top.A / 255.0;
        return Color.FromRgb(Mix(top.R, bottom.R), Mix(top.G, bottom.G), Mix(top.B, bottom.B));

        byte Mix(byte a, byte b) => (byte)Math.Round(a * alpha + b * (1 - alpha));
    }

    public static double Contrast(Color a, Color b)
    {
        var (light, dark) = (Math.Max(Luminance(a), Luminance(b)), Math.Min(Luminance(a), Luminance(b)));
        return (light + 0.05) / (dark + 0.05);
    }

    private static double Luminance(Color color)
    {
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);

        static double Linear(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }
}
