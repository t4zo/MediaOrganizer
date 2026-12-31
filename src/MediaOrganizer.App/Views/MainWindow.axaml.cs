using Avalonia.Controls;
using Avalonia.Input;
using MediaOrganizer.App.ViewModels;

namespace MediaOrganizer.App.Views;

public sealed partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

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
