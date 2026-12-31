using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;

namespace MediaOrganizer.App.Controls;

/// <summary>
/// Esqueleto das páginas com arte: barras no topo, lista à esquerda, título sobre a arte, conteúdo e barra inferior.
/// Tudo o que fica sobre a arte usa o tema escuro, porque a arte é escura nos dois temas.
/// </summary>
[PseudoClasses(":compact")]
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

    /// <summary>Largura da página numa janela de 1.100 px (o menu ocupa 232).</summary>
    private const double CompactBelow = 868;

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

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty) PseudoClasses.Set(":compact", Bounds.Width < CompactBelow);
    }
}
