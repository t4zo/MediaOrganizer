using Avalonia.Controls;
using MediaOrganizer.App.ViewModels;

namespace MediaOrganizer.App.Views;

public sealed partial class CollectionView : UserControl
{
    public CollectionView() => InitializeComponent();

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems is [SeriesReportViewModel series] && DataContext is CollectionViewModel collection) collection.OpenCommand.Execute(series);
    }
}
