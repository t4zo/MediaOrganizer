using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.ViewModels;

namespace MediaOrganizer.App.Views;

public sealed partial class MainWindow : Window
{
    /// <summary>Altura da notificação quando a barra inferior tem a altura normal, e nas páginas sem ela.</summary>
    private const double ToastRoom = 96;

    public MainWindow()
    {
        InitializeComponent();
        ToastCard.LayoutUpdated += (_, _) => KeepToastAboveTheBottomBar();
        Activated += (_, _) => (DataContext as MainWindowViewModel)?.WindowActivated();
    }

    private void KeepToastAboveTheBottomBar()
    {
        if (!ToastCard.IsVisible) return;
        var room = Math.Max(ToastRoom, PageHost.FindDescendantOfType<MediaPage>()?.BarRoom ?? 0);
        if (ToastCard.Margin.Bottom != room) ToastCard.Margin = new Thickness(ToastCard.Margin.Left, 0, ToastCard.Margin.Right, room);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        (DataContext as MainWindowViewModel)?.SaveBeforeClosing();
        base.OnClosing(e);
    }

    /// <summary>
    /// Só o Esc que ninguém usou: um KeyBinding na janela o pegaria antes do campo em edição ou da lista suspensa aberta.
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key != Key.Escape || DataContext is not MainWindowViewModel shell) return;
        shell.CloseDialogCommand.Execute(null);
        e.Handled = true;
    }
}
