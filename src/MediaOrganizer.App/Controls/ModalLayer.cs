using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace MediaOrganizer.App.Controls;

/// <summary>
/// Camada dos diálogos. Enquanto aparece, o teclado é dela: o foco entra no controle marcado com
/// <see cref="TakesFocusProperty"/>, Tab dá a volta aqui dentro e os atalhos da página não valem. Ao sumir, o foco
/// volta para onde estava.
/// </summary>
public sealed class ModalLayer : Border
{
    /// <summary>O controle do diálogo que começa com o foco.</summary>
    public static readonly AttachedProperty<bool> TakesFocusProperty =
        AvaloniaProperty.RegisterAttached<ModalLayer, InputElement, bool>("TakesFocus");

    private static readonly RelayCommand Nothing = new(() => { });

    private InputElement? _before; // quem tinha o foco
    private InputElement? _working; // o mesmo, enquanto se espera que ele volte a ligar
    private NavigationMethod _method;

    public ModalLayer()
    {
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        AddHandler(LostFocusEvent, OnLostFocus, handledEventsToo: true);
    }

    public static bool GetTakesFocus(InputElement control) => control.GetValue(TakesFocusProperty);

    public static void SetTakesFocus(InputElement control, bool value) => control.SetValue(TakesFocusProperty, value);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsVisibleProperty || TopLevel.GetTopLevel(this) is not { } window) return;
        if (IsVisible) Open(window);
        else Close();
    }

    private void Open(TopLevel window)
    {
        Watch(null);
        var focused = window.FocusManager?.GetFocusedElement() as InputElement;
        if (focused is not null || _before is null) // sem foco nenhum, este diálogo pode ter vindo logo depois de outro
        {
            _before = focused;
            // O contorno do foco só aparece para quem está usando o teclado.
            _method = focused?.Classes.Contains(":focus-visible") == true ? NavigationMethod.Tab : NavigationMethod.Unspecified;
        }
        // Os atalhos ficam na janela; os daqui são consultados antes.
        foreach (var shortcut in window.KeyBindings) KeyBindings.Add(new KeyBinding { Gesture = shortcut.Gesture, Command = Nothing });
        Dispatcher.UIThread.Post(FocusInside, DispatcherPriority.Loaded); // com o diálogo já montado
    }

    private void Close()
    {
        KeyBindings.Clear();
        // Depois de quem abriu o diálogo continuar: o botão dele fica desligado até lá.
        Dispatcher.UIThread.Post(GiveBack, DispatcherPriority.Loaded);
    }

    private void FocusInside()
    {
        if (!IsVisible || IsKeyboardFocusWithin) return;
        var first = this.GetVisualDescendants().OfType<InputElement>().FirstOrDefault(GetTakesFocus);
        first?.Focus(_method);
        if (first is TextBox text) text.SelectAll();
    }

    /// <summary>Um botão que desliga enquanto trabalha perde o foco, e o Tab seguinte sairia do diálogo.</summary>
    private void OnLostFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source is InputElement { IsEffectivelyEnabled: false }) Dispatcher.UIThread.Post(FocusInside, DispatcherPriority.Loaded);
    }

    private void GiveBack()
    {
        if (IsVisible || _before is not { } before) return;
        var moved = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not null;
        if (!moved && before is { IsEffectivelyVisible: true, IsEffectivelyEnabled: false } && TopLevel.GetTopLevel(before) is not null) Watch(before);
        else
        {
            Watch(null);
            _before = null;
            if (!moved) before.Focus(_method);
        }
    }

    /// <summary>Espera o botão que abriu o diálogo terminar o que está fazendo.</summary>
    private void Watch(InputElement? control)
    {
        if (_working == control) return;
        if (_working is not null)
        {
            _working.PropertyChanged -= OnWorkingChanged;
            _working.DetachedFromVisualTree -= OnWorkingDetached;
        }
        _working = control;
        if (control is not null)
        {
            control.PropertyChanged += OnWorkingChanged;
            control.DetachedFromVisualTree += OnWorkingDetached;
        }
    }

    private void OnWorkingChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsEffectivelyEnabledProperty) Dispatcher.UIThread.Post(GiveBack, DispatcherPriority.Loaded);
    }

    private void OnWorkingDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        Watch(null);
        _before = null;
    }
}
