using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace MediaOrganizer.App.Controls;

/// <summary>Cartões com pôster. Clique, Enter e Espaço abrem; as setas só movem o foco.</summary>
public class PosterList : ListBox
{
    public static readonly StyledProperty<ICommand?> OpenCommandProperty = AvaloniaProperty.Register<PosterList, ICommand?>(nameof(OpenCommand));

    /// <summary>Folga em volta do cartão focado: ele não para sob o esmaecer das bordas.</summary>
    private const double Room = 24;

    private bool _keepScroll;

    public PosterList()
    {
        // Rolar ao selecionar ou focar com o mouse tiraria o cartão de baixo do ponteiro no meio do clique.
        AutoScrollToSelectedItem = false;
        ScrollViewer.SetBringIntoViewOnFocusChange(this, false);
        AddHandler(TappedEvent, (_, e) => Open(CardFrom(e.Source)));
    }

    /// <summary>Um cartão desta lista vai ser aberto.</summary>
    public event EventHandler? Opened;

    /// <summary>Recebe o item do cartão aberto.</summary>
    public ICommand? OpenCommand
    {
        get => GetValue(OpenCommandProperty);
        set => SetValue(OpenCommandProperty, value);
    }

    /// <summary>Devolve o foco a um cartão; só rola a lista até ele se for pedido, ou se ele estiver longe demais para existir na tela.</summary>
    public void FocusItem(object item, bool reveal)
    {
        if (ContainerFromItem(item) is null) reveal = true;
        if (reveal) ScrollIntoView(item);
        _keepScroll = !reveal;
        ContainerFromItem(item)?.Focus(NavigationMethod.Directional);
        _keepScroll = false;
    }

    protected virtual void Reveal(Control card) => card.BringIntoView(new Rect(card.Bounds.Size).Inflate(Room));

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) => new PosterListItem();

    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey) => NeedsContainer<PosterListItem>(item, out recycleKey);

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        if (CardFrom(e.Source) is not { } card) return;
        KeyboardNavigation.SetTabOnceActiveElement(this, card);
        if (e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional && !_keepScroll) Reveal(card);
    }

    /// <summary>A lista do Avalonia moveria a seleção, que aqui não aparece: o que se vê é o contorno do foco.</summary>
    internal bool OnCardKey(PosterListItem card, Key key)
    {
        switch (key)
        {
            case Key.Enter or Key.Space:
                Open(card);
                return true;
            case Key.Left:
                return FocusAt(IndexFromContainer(card) - 1);
            case Key.Right:
                return FocusAt(IndexFromContainer(card) + 1);
            case Key.Home:
                return FocusAt(0);
            case Key.End:
                return FocusAt(ItemCount - 1);
            case Key.Up or Key.Down when ItemsPanelRoot is WrapPanel panel:
                return NextRow(panel, card, down: key == Key.Down)?.Focus(NavigationMethod.Directional) ?? true;
            default:
                return false;
        }
    }

    /// <summary>Nas pontas não há para onde ir, mas a tecla já foi tratada.</summary>
    private bool FocusAt(int index)
    {
        if (index < 0 || index >= ItemCount) return true;
        ScrollIntoView(index);
        ContainerFromIndex(index)?.Focus(NavigationMethod.Directional);
        return true;
    }

    private static Control? NextRow(WrapPanel panel, Control card, bool down) => panel.Children
        .Where(c => down ? c.Bounds.Top > card.Bounds.Top : c.Bounds.Top < card.Bounds.Top)
        .MinBy(c => (Math.Abs(c.Bounds.Top - card.Bounds.Top), Math.Abs(c.Bounds.Left - card.Bounds.Left)));

    private static PosterListItem? CardFrom(object? source) => (source as Visual)?.FindAncestorOfType<PosterListItem>(includeSelf: true);

    private void Open(PosterListItem? card)
    {
        if (card is null || ItemFromContainer(card) is not { } item || OpenCommand is not { } command || !command.CanExecute(item)) return;
        Opened?.Invoke(this, EventArgs.Empty);
        command.Execute(item);
    }
}

/// <summary>Um cartão de <see cref="PosterList"/>.</summary>
public sealed class PosterListItem : ListBoxItem
{
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.None && this.FindAncestorOfType<PosterList>() is { } list) e.Handled = list.OnCardKey(this, e.Key);
        if (!e.Handled) base.OnKeyDown(e);
    }
}
