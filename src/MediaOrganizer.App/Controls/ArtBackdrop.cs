using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using MediaOrganizer.App.ViewModels;

namespace MediaOrganizer.App.Controls;

/// <summary>
/// Arte do título no topo da janela, com um véu escuro que garante a leitura e um esmaecer até a cor da página.
/// Sem imagem, um degradê escuro neutro: o que está por cima não muda de cor.
/// </summary>
[PseudoClasses(":image")]
public sealed class ArtBackdrop : TemplatedControl
{
    public static readonly StyledProperty<Bitmap?> SourceProperty = AvaloniaProperty.Register<ArtBackdrop, Bitmap?>(nameof(Source));

    public static readonly StyledProperty<ArtLayout> ArtLayoutProperty = AvaloniaProperty.Register<ArtBackdrop, ArtLayout>(nameof(ArtLayout));

    /// <summary>Até onde vai o texto sobre a arte da série; o véu do lado esquerdo cobre ao menos isso.</summary>
    public static readonly StyledProperty<double> TextRightProperty = AvaloniaProperty.Register<ArtBackdrop, double>(nameof(TextRight));

    private LinearGradientBrush? _sideVeil;

    public Bitmap? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public ArtLayout ArtLayout
    {
        get => GetValue(ArtLayoutProperty);
        set => SetValue(ArtLayoutProperty, value);
    }

    public double TextRight
    {
        get => GetValue(TextRightProperty);
        set => SetValue(TextRightProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _sideVeil = e.NameScope.Find<Border>("PART_SideVeil")?.Background as LinearGradientBrush;
        UpdateSideVeil();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SourceProperty) PseudoClasses.Set(":image", Source is not null);
        if (change.Property == TextRightProperty || change.Property == BoundsProperty) UpdateSideVeil();
    }

    /// <summary>Forte até 45% da largura (ou até o fim do texto) e mais fraco nos 37% seguintes.</summary>
    private void UpdateSideVeil()
    {
        if (_sideVeil is null) return;
        var strong = Math.Max(0.45 * Bounds.Width, TextRight + 24);
        _sideVeil.StartPoint = new RelativePoint(strong, 0, RelativeUnit.Absolute);
        _sideVeil.EndPoint = new RelativePoint(strong + 0.37 * Bounds.Width, 0, RelativeUnit.Absolute);
    }
}
