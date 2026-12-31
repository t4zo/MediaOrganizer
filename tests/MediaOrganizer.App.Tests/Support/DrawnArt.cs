using SkiaSharp;

namespace MediaOrganizer.App.Tests.Support;

/// <summary>Capas e fundos desenhados por código, para as imagens da documentação não usarem arte de verdade.</summary>
internal static class DrawnArt
{
    internal enum Scene { Hills, Forest, City, Sea, Desert }

    /// <param name="title">Escrito em cima, longe do contador das capas da Coleção; sem ele, é um fundo.</param>
    public static byte[] Draw(int width, int height, float hue, Scene scene, string? title = null)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint { IsAntialias = true };
        var unit = Math.Min(width, height * 1.4f);
        var horizon = title is null ? 0.3f : 0.52f; // de um fundo, as telas mostram só a parte de cima

        paint.Shader = SKShader.CreateLinearGradient(default, new SKPoint(0, height * (horizon + 0.25f)),
            [Color(hue + 25, 55, 20), Color(hue + 5, 55, 48), Color(hue - 25, 75, 78)], [0, 0.55f, 1], SKShaderTileMode.Clamp);
        canvas.DrawRect(0, 0, width, height, paint);
        var sun = new SKPoint(width * 0.62f, height * (horizon - 0.12f));
        paint.Shader = SKShader.CreateRadialGradient(sun, unit * 0.34f, [Color(hue - 25, 90, 90).WithAlpha(170), Color(hue - 25, 90, 90).WithAlpha(0)], SKShaderTileMode.Clamp);
        canvas.DrawCircle(sun, unit * 0.34f, paint);
        paint.Shader = null;
        paint.Color = Color(hue - 25, 90, 93);
        canvas.DrawCircle(sun, unit * (title is null ? 0.055f : 0.085f), paint);

        for (var layer = 0; layer < 4; layer++)
        {
            paint.Color = Color(hue + 15, 42, 40 - 10 * layer);
            using var path = Ground(width, height, horizon, scene, layer);
            canvas.DrawPath(path, paint);
        }
        if (scene == Scene.Sea) DrawReflection(canvas, paint, height, horizon, sun.X, unit, hue);
        if (title is not null) DrawTitle(canvas, paint, width, title);

        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>O contorno de uma camada do chão, da mais distante (0) à mais próxima (3).</summary>
    private static SKPath Ground(int width, int height, float horizon, Scene scene, int layer)
    {
        var path = new SKPath();
        path.MoveTo(0, height);
        var random = new Random(31 * (int)scene + layer);
        var top = height * (horizon + 0.11f * layer);
        switch (scene)
        {
            case Scene.City:
                for (float x = 0; x < width;)
                {
                    var next = x + height * (0.05f + 0.06f * random.NextSingle());
                    var roof = top - height * 0.2f * random.NextSingle();
                    path.LineTo(x, roof);
                    path.LineTo(next, roof);
                    x = next;
                }
                break;
            case Scene.Forest:
                for (float x = 0; x < width;)
                {
                    var tree = height * (0.05f + 0.02f * layer) * (0.7f + 0.6f * random.NextSingle());
                    path.LineTo(x, top + tree * 0.6f);
                    path.LineTo(x + tree * 0.32f, top - tree);
                    path.LineTo(x + tree * 0.64f, top + tree * 0.6f);
                    x += tree * 0.5f;
                }
                break;
            default:
                var (rise, length) = scene switch { Scene.Sea => (0.012f, 0.35f), Scene.Desert => (0.045f, 1.1f), _ => (0.1f, 0.62f) };
                if (scene == Scene.Sea) top += height * 0.05f;
                var phase = random.NextSingle() * 6;
                for (float x = 0; x <= width; x += 2)
                {
                    var t = x / height / length * MathF.Tau;
                    path.LineTo(x, top - height * rise * (MathF.Sin(t + phase) + 0.45f * MathF.Sin(2.3f * t + 2 * phase)));
                }
                break;
        }
        path.LineTo(width, height);
        path.Close();
        return path;
    }

    private static void DrawReflection(SKCanvas canvas, SKPaint paint, int height, float horizon, float center, float unit, float hue)
    {
        for (var i = 0; i < 9; i++)
        {
            var half = unit * (0.05f + 0.012f * (i * 5 % 7));
            paint.Color = Color(hue - 25, 85, 82).WithAlpha((byte)(150 - 13 * i));
            canvas.DrawRoundRect(center - half, height * (horizon + 0.08f + 0.04f * i), half * 2, height * 0.008f, height * 0.004f, height * 0.004f, paint);
        }
    }

    private static void DrawTitle(SKCanvas canvas, SKPaint paint, int width, string title)
    {
        using var typeface = SKTypeface.FromFamilyName(null, SKFontStyle.Bold);
        using var font = new SKFont(typeface, width * 0.13f);
        var lines = title.ToUpperInvariant().Split(' ').Aggregate(new List<string>(), (all, word) =>
        {
            if (all.Count > 0 && font.MeasureText($"{all[^1]} {word}") < width * 0.84f) all[^1] += " " + word;
            else all.Add(word);
            return all;
        });
        paint.Color = SKColors.White;
        for (var i = 0; i < lines.Count; i++)
            canvas.DrawText(lines[i], width / 2f, width * 0.12f + (i + 1) * font.Size * 1.1f, SKTextAlign.Center, font, paint);
    }

    private static SKColor Color(float hue, float saturation, float light) => SKColor.FromHsl((hue + 360) % 360, saturation, light);
}
