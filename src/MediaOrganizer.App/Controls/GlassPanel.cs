using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.VisualTree;

namespace MediaOrganizer.App.Controls;

/// <summary>Onde o vidro é usado; cada uso tem a sua cor.</summary>
public enum GlassKind { Controls, Sidebar, BottomBar }

/// <summary>
/// O vidro do app: desfoca o que está atrás e aplica cor, contorno e sombra.
/// É o único lugar que sabe como o vidro é feito; trocar de técnica (ou de biblioteca) mexe só aqui e em GlassPanel.axaml.
/// </summary>
public sealed class GlassPanel : ContentControl
{
    public static readonly StyledProperty<GlassKind> KindProperty =
        AvaloniaProperty.Register<GlassPanel, GlassKind>(nameof(Kind));

    public static readonly DirectProperty<GlassPanel, bool> IsSolidProperty =
        AvaloniaProperty.RegisterDirect<GlassPanel, bool>(nameof(IsSolid), g => g.IsSolid);

    private IPlatformSettings? _platform;

    /// <summary>Simula o alto contraste nos testes.</summary>
    internal static bool? ForceSolid { get; set; }

    public GlassKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <summary>Com o alto contraste do sistema ligado, o vidro vira cor sólida, sem desfoque.</summary>
    public bool IsSolid
    {
        get;
        private set => SetAndRaise(IsSolidProperty, ref field, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _platform = this.GetPlatformSettings();
        if (_platform is null) return;
        _platform.ColorValuesChanged += OnColorValuesChanged;
        UpdateSolid(_platform.GetColorValues());
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_platform is not null) _platform.ColorValuesChanged -= OnColorValuesChanged;
        _platform = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnColorValuesChanged(object? sender, PlatformColorValues values) => UpdateSolid(values);

    private void UpdateSolid(PlatformColorValues values) =>
        IsSolid = ForceSolid ?? values.ContrastPreference == ColorContrastPreference.High;
}
