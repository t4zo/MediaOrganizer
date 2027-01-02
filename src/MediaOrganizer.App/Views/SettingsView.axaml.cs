using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using MediaOrganizer.App.ViewModels;

namespace MediaOrganizer.App.Views;

public sealed partial class SettingsView : UserControl
{
    private UpdateViewModel? _updates;

    public SettingsView()
    {
        InitializeComponent();
        // Um só para todos os campos: o evento sobe até aqui.
        LostFocus += (_, _) => (DataContext as ICommitsEdits)?.CommitEdits();
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        _updates = (DataContext as SettingsViewModel)?.Updates;
        if (_updates is null) return;
        _updates.PropertyChanged += OnUpdatesChanged;
        ShowAboutIfRequested();
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        if (_updates is not null) _updates.PropertyChanged -= OnUpdatesChanged;
        _updates = null;
        base.OnUnloaded(e);
    }

    private void OnUpdatesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UpdateViewModel.AboutRequested)) ShowAboutIfRequested();
    }

    /// <summary>"Sobre" é o último grupo da tela.</summary>
    private void ShowAboutIfRequested()
    {
        if (_updates is not { AboutRequested: true }) return;
        _updates.AboutRequested = false;
        this.FindDescendantOfType<ScrollViewer>()?.ScrollToEnd();
    }
}
