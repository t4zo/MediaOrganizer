using Avalonia.Controls;
using MediaOrganizer.App.ViewModels;

namespace MediaOrganizer.App.Views;

public sealed partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        // Um só para todos os campos: o evento sobe até aqui.
        LostFocus += (_, _) => (DataContext as ICommitsEdits)?.CommitEdits();
    }
}
