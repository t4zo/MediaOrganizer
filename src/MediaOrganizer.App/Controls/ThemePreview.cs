using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace MediaOrganizer.App.Controls;

/// <summary>
/// Miniatura da janela em um tema, ou metade em cada um. Desenhada com os tokens do tema pedido, e não com um
/// <see cref="ThemeVariantScope"/>: dentro de um modelo de dados, ele nasce sem cores quando o tema pedido é o que já está em uso.
/// </summary>
public sealed class ThemePreview : Control
{
    public static readonly StyledProperty<IReadOnlyList<ThemeVariant>?> VariantsProperty =
        AvaloniaProperty.Register<ThemePreview, IReadOnlyList<ThemeVariant>?>(nameof(Variants));

    static ThemePreview() => AffectsRender<ThemePreview>(VariantsProperty);

    public IReadOnlyList<ThemeVariant>? Variants
    {
        get => GetValue(VariantsProperty);
        set => SetValue(VariantsProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Variants is not { Count: > 0 } variants) return;
        using var _ = context.PushClip(new RoundedRect(new Rect(Bounds.Size), 14));
        var width = Bounds.Width / variants.Count;
        for (var i = 0; i < variants.Count; i++) Draw(context, new Rect(i * width, 0, width, Bounds.Height), variants[i]);
    }

    private void Draw(DrawingContext context, Rect window, ThemeVariant variant)
    {
        context.FillRectangle(Brush("AppBackgroundBrush", variant), window);
        var inside = window.Deflate(7);

        var menu = inside.WithWidth((inside.Width - 7) * 0.3);
        context.FillRectangle(Brush("CardBrush", variant), menu, 7);
        var line = new Rect(menu.X + 6, menu.Y + 8, menu.Width - 12, 6);
        context.FillRectangle(Brush("AccentTextBrush", variant), line, 3);
        context.FillRectangle(Brush("FillBrush", variant), line.Translate(new Vector(0, 11)).WithHeight(5), 2.5f);
        context.FillRectangle(Brush("FillBrush", variant), line.Translate(new Vector(0, 21)).WithHeight(5), 2.5f);

        var page = new Rect(menu.Right + 7, inside.Y + 4, inside.Right - menu.Right - 7, inside.Height - 4);
        context.FillRectangle(Brush("TextBrush", variant), new Rect(page.X, page.Y, page.Width * 0.6, 7), 3.5f);
        context.FillRectangle(Brush("CardBrush", variant), new Rect(page.X, page.Y + 13, page.Width, page.Height - 13), 7);
    }

    private IBrush Brush(string token, ThemeVariant variant) =>
        this.TryFindResource(token, variant, out var value) && value is IBrush brush ? brush : Brushes.Transparent;
}
