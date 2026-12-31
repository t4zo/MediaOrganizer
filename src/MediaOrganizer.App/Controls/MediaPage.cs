using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace MediaOrganizer.App.Controls;

/// <summary>
/// Esqueleto das páginas com arte: barras no topo, lista à esquerda, título sobre a arte, conteúdo e barra inferior.
/// Tudo o que fica sobre a arte usa o tema escuro, porque a arte é escura nos dois temas.
/// </summary>
[PseudoClasses(":compact")]
[TemplatePart("PART_BottomBar", typeof(GlassPanel))]
public sealed class MediaPage : TemplatedControl
{
    public static readonly StyledProperty<object?> ToolbarProperty = AvaloniaProperty.Register<MediaPage, object?>(nameof(Toolbar));
    public static readonly StyledProperty<object?> LibraryBarProperty = AvaloniaProperty.Register<MediaPage, object?>(nameof(LibraryBar));
    public static readonly StyledProperty<object?> ListToolsProperty = AvaloniaProperty.Register<MediaPage, object?>(nameof(ListTools));
    public static readonly StyledProperty<object?> ListProperty = AvaloniaProperty.Register<MediaPage, object?>(nameof(List));
    public static readonly StyledProperty<object?> HeroProperty = AvaloniaProperty.Register<MediaPage, object?>(nameof(Hero));
    public static readonly StyledProperty<object?> HeroActionsProperty = AvaloniaProperty.Register<MediaPage, object?>(nameof(HeroActions));
    public static readonly StyledProperty<object?> NoticesProperty = AvaloniaProperty.Register<MediaPage, object?>(nameof(Notices));
    public static readonly StyledProperty<object?> BodyProperty = AvaloniaProperty.Register<MediaPage, object?>(nameof(Body));
    public static readonly StyledProperty<object?> BottomBarProperty = AvaloniaProperty.Register<MediaPage, object?>(nameof(BottomBar));
    public static readonly StyledProperty<object?> EmptyProperty = AvaloniaProperty.Register<MediaPage, object?>(nameof(Empty));

    public static readonly StyledProperty<bool> HasResultsProperty = AvaloniaProperty.Register<MediaPage, bool>(nameof(HasResults));

    /// <summary>
    /// Para o painel de linhas de um cartão que pode ir até o fim da página: quando as linhas chegam à barra inferior,
    /// deixa uma folga depois da última; e ao trazer uma linha à vista (com o teclado, por exemplo) não a deixa atrás
    /// da barra.
    /// </summary>
    public static readonly AttachedProperty<bool> HasEndRoomProperty = AvaloniaProperty.RegisterAttached<MediaPage, Panel, bool>("HasEndRoom");

    /// <summary>O que o cartão passa da base da janela.</summary>
    private const double CardOverflow = 22;

    /// <summary>A barra inferior (cresce com o conteúdo), a folga dela até a base (14) e um respiro (14).</summary>
    internal double BarRoom => _bottomBar is { IsEffectivelyVisible: true } bar ? bar.Bounds.Height + 14 + 14 : 0;

    private GlassPanel? _bottomBar;

    /// <summary>Largura da página numa janela de 1.100 px (o menu ocupa 232).</summary>
    private const double CompactBelow = 868;

    static MediaPage() => HasEndRoomProperty.Changed.AddClassHandler<Panel>((panel, e) =>
    {
        if (e.NewValue is not true) return;
        panel.LayoutUpdated += (_, _) => UpdateEndRoom(panel);
        panel.AddHandler(RequestBringIntoViewEvent, (_, request) =>
            request.TargetRect = request.TargetRect.WithHeight(request.TargetRect.Height + panel.Margin.Bottom));
    });

    private static void UpdateEndRoom(Panel panel)
    {
        if (!panel.IsEffectivelyVisible || panel.FindAncestorOfType<MediaPage>() is not { } page ||
            panel.FindAncestorOfType<ScrollViewer>()?.TranslatePoint(default, page) is not { } top) return;
        // Sem contar a própria folga: assim ligar ou desligar não muda a conta.
        var rows = panel.DesiredSize.Height - panel.Margin.Bottom;
        var room = top.Y + rows > page.Bounds.Height - page.BarRoom ? page.BarRoom + CardOverflow : 0;
        if (panel.Margin.Bottom != room) panel.Margin = new Thickness(panel.Margin.Left, panel.Margin.Top, panel.Margin.Right, room);
    }

    /// <summary>Título da página e ações principais.</summary>
    public object? Toolbar
    {
        get => GetValue(ToolbarProperty);
        set => SetValue(ToolbarProperty, value);
    }

    /// <summary>Pasta da biblioteca e opções da análise.</summary>
    public object? LibraryBar
    {
        get => GetValue(LibraryBarProperty);
        set => SetValue(LibraryBarProperty, value);
    }

    /// <summary>Busca e filtro, acima da lista.</summary>
    public object? ListTools
    {
        get => GetValue(ListToolsProperty);
        set => SetValue(ListToolsProperty, value);
    }

    public object? List
    {
        get => GetValue(ListProperty);
        set => SetValue(ListProperty, value);
    }

    /// <summary>Título do item selecionado, sobre a arte.</summary>
    public object? Hero
    {
        get => GetValue(HeroProperty);
        set => SetValue(HeroProperty, value);
    }

    public object? HeroActions
    {
        get => GetValue(HeroActionsProperty);
        set => SetValue(HeroActionsProperty, value);
    }

    /// <summary>Avisos da página inteira.</summary>
    public object? Notices
    {
        get => GetValue(NoticesProperty);
        set => SetValue(NoticesProperty, value);
    }

    public object? Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    public object? BottomBar
    {
        get => GetValue(BottomBarProperty);
        set => SetValue(BottomBarProperty, value);
    }

    /// <summary>O que aparece antes da primeira análise, no lugar da lista e do detalhe.</summary>
    public object? Empty
    {
        get => GetValue(EmptyProperty);
        set => SetValue(EmptyProperty, value);
    }

    public bool HasResults
    {
        get => GetValue(HasResultsProperty);
        set => SetValue(HasResultsProperty, value);
    }

    public static bool GetHasEndRoom(Panel panel) => panel.GetValue(HasEndRoomProperty);

    public static void SetHasEndRoom(Panel panel, bool value) => panel.SetValue(HasEndRoomProperty, value);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _bottomBar = e.NameScope.Find<GlassPanel>("PART_BottomBar");
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty) PseudoClasses.Set(":compact", Bounds.Width < CompactBelow);
    }
}
