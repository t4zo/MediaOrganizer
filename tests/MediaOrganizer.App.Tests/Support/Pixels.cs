using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace MediaOrganizer.App.Tests.Support;

/// <summary>Um quadro desenhado da janela, para conferir cores.</summary>
internal sealed class Pixels
{
    private readonly byte[] _bytes; // BGRA
    private readonly int _stride;
    private readonly double _scale;

    private Pixels(TopLevel window)
    {
        AppHarness.Pump();
        using var frame = window.CaptureRenderedFrame()!;
        Size = frame.PixelSize;
        _scale = window.RenderScaling;
        _stride = Size.Width * 4;
        _bytes = new byte[_stride * Size.Height];
        unsafe
        {
            fixed (byte* target = _bytes)
                frame.CopyPixels(new PixelRect(Size), (nint)target, _bytes.Length, _stride);
        }
        IsRgba = frame.Format == PixelFormat.Rgba8888;
    }

    private bool IsRgba { get; }

    public PixelSize Size { get; }

    public static Pixels Of(TopLevel window) => new(window);

    public static Color At(TopLevel window, Point point) => Of(window)[point.X, point.Y];

    /// <summary>Cor num ponto da janela (medidas independentes da escala da tela).</summary>
    public Color this[double x, double y]
    {
        get
        {
            var i = (int)(y * _scale) * _stride + (int)(x * _scale) * 4;
            return IsRgba ? Color.FromRgb(_bytes[i], _bytes[i + 1], _bytes[i + 2]) : Color.FromRgb(_bytes[i + 2], _bytes[i + 1], _bytes[i]);
        }
    }

    /// <summary>Bytes de um retângulo, para comparar áreas inteiras.</summary>
    public byte[] Area(Rect area)
    {
        var (left, top) = ((int)(area.X * _scale) * 4, (int)(area.Y * _scale));
        var (width, height) = ((int)(area.Width * _scale) * 4, (int)(area.Height * _scale));
        var result = new byte[width * height];
        for (var y = 0; y < height; y++) Array.Copy(_bytes, (top + y) * _stride + left, result, y * width, width);
        return result;
    }

    public int Count(Rect area, Color color)
    {
        var count = 0;
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
                if (this[x, y] == color) count++;
        return count;
    }

    public static double Distance(Color a, Color b) => Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));
}
