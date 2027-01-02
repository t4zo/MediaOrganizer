using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using MediaOrganizer.App.Controls;
using MediaOrganizer.App.ViewModels;

namespace MediaOrganizer.App.Views;

public sealed partial class CollectionView : UserControl
{
    /// <summary>A série que tirou a lista da tela.</summary>
    private SeriesReportViewModel? _openedFromList;

    /// <summary>Foi pela prateleira de cima: a mesma série também está em outra.</summary>
    private bool _openedFromUpcoming;

    public CollectionView()
    {
        InitializeComponent();
        ListPage.PropertyChanged += OnListPagePropertyChanged;
        UpcomingShelf.Opened += (_, _) => _openedFromUpcoming = true;
        // Outro filtro ou outra busca é outra lista: começa do topo.
        Filters.SelectionChanged += (_, _) => ScrollGridToTop();
        Search.TextChanged += (_, _) => ScrollGridToTop();
    }

    private void ScrollGridToTop()
    {
        if (SeriesGrid.Scroll is { } scroll) scroll.Offset = default;
    }

    private void OnListPagePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != IsVisibleProperty || DataContext is not CollectionViewModel collection) return;
        // Ainda carregando, a tela é nova e já nasce com a série aberta: esta lista nunca foi rolada.
        if (e.NewValue is false) _openedFromList = IsLoaded ? collection.OpenSeries : null;
        else Dispatcher.UIThread.Post(() => FocusLastOpened(collection), DispatcherPriority.Loaded); // com a lista já no lugar
    }

    /// <summary>Ao voltar, a rolagem fica onde estava, a não ser que a pessoa tenha andado até outra série.</summary>
    private void FocusLastOpened(CollectionViewModel collection)
    {
        if (collection.LastOpened is not { } series) return;
        PosterList[] lists = collection.ShowShelves ? [ToCompleteShelf, CompletedShelf] : [SeriesGrid];
        if (_openedFromUpcoming && collection.ShowShelves && series == _openedFromList) lists = [UpcomingShelf, .. lists];
        _openedFromUpcoming = false;
        lists.FirstOrDefault(l => l.Items.Contains(series))?.FocusItem(series, reveal: series != _openedFromList);
    }
}
