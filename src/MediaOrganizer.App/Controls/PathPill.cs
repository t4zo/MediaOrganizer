using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace MediaOrganizer.App.Controls;

/// <summary>Pasta da biblioteca: mostra o caminho; clicar nele abre um campo para digitar ou colar.</summary>
[PseudoClasses(":editing")]
[TemplatePart("PART_Path", typeof(Button))]
[TemplatePart("PART_Text", typeof(TextBox))]
public sealed class PathPill : TemplatedControl
{
    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<PathPill, string>(nameof(Text), "", defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string?> PlaceholderTextProperty =
        AvaloniaProperty.Register<PathPill, string?>(nameof(PlaceholderText));

    public static readonly StyledProperty<ICommand?> ChooseCommandProperty =
        AvaloniaProperty.Register<PathPill, ICommand?>(nameof(ChooseCommand));

    private Button? _path;
    private TextBox? _field;
    private bool _typing;
    private string _before = "";

    public PathPill() => Update();

    public string Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string? PlaceholderText
    {
        get => GetValue(PlaceholderTextProperty);
        set => SetValue(PlaceholderTextProperty, value);
    }

    public ICommand? ChooseCommand
    {
        get => GetValue(ChooseCommandProperty);
        set => SetValue(ChooseCommandProperty, value);
    }

    /// <summary>O campo está aberto: em uso, ou sem caminho nenhum para mostrar.</summary>
    public bool IsEditing { get; private set; }

    public void BeginEdit()
    {
        if (_field is null) return;
        StartTyping();
        _field.Focus();
        _field.SelectAll();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _path = e.NameScope.Get<Button>("PART_Path");
        _field = e.NameScope.Get<TextBox>("PART_Text");
        _path.Click += (_, _) => BeginEdit();
        _field.GotFocus += (_, _) => StartTyping();
        _field.LostFocus += (_, _) => EndEditUnlessInUse();
        _field.AddHandler(KeyDownEvent, OnFieldKeyDown, RoutingStrategies.Tunnel);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty) Update();
    }

    private void StartTyping()
    {
        if (_typing) return;
        _typing = true;
        _before = Text;
        Update();
    }

    private void OnFieldKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape)) return;
        if (e.Key == Key.Escape) SetCurrentValue(TextProperty, _before);
        e.Handled = true;
        EndEdit();
        _path?.Focus(); // só recebe o foco se o caminho aparecer
    }

    /// <summary>O menu de contexto (colar) tira o foco do campo sem que a pessoa tenha saído dele.</summary>
    private void EndEditUnlessInUse()
    {
        if (_field is null or { IsKeyboardFocusWithin: true }) return;
        if (_field.ContextFlyout is { IsOpen: true } menu)
        {
            // O menu é um só para todos os campos do app: ficar inscrito nele prenderia a tela na memória.
            menu.Closed -= OnMenuClosed;
            menu.Closed += OnMenuClosed;
        }
        else EndEdit();
    }

    private void OnMenuClosed(object? sender, EventArgs e)
    {
        if (sender is FlyoutBase menu) menu.Closed -= OnMenuClosed;
        Dispatcher.UIThread.Post(EndEditUnlessInUse);
    }

    private void EndEdit()
    {
        _typing = false;
        Update();
    }

    private void Update()
    {
        IsEditing = _typing || string.IsNullOrEmpty(Text);
        PseudoClasses.Set(":editing", IsEditing);
    }
}
