using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using MediaOrganizer.App.ViewModels;

namespace MediaOrganizer.App.Views;

/// <summary>Uma série da Coleção aberta sobre a arte dela.</summary>
public sealed partial class SeriesView : UserControl
{
    /// <summary>Largura da página numa janela de 1.100 px.</summary>
    private const double CompactBelow = 868;

    // Larguras com folga: uma temporada de dois dígitos, "Especiais" e o resumo da temporada com o espaço antes dele.
    private const double SeasonTab = 117, SpecialsTab = 96, Summary = 200;

    private SeriesReportViewModel? _series;
    private bool _showingSeasons;

    public SeriesView()
    {
        InitializeComponent();
        Details.DataContextChanged += (_, _) => ShowSeries(Details.DataContext as SeriesReportViewModel);
        Tabs.SelectionChanged += OnSeasonChosen;
        List.SelectionChanged += OnSeasonChosen;
        LayoutUpdated += (_, _) => ReportTextRight();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
        {
            Classes.Set("compact", Bounds.Width < CompactBelow);
            ChoosePicker();
        }
        // Com o foco na página, as teclas de rolagem já valem; e segurar o Enter que a abriu não aciona nenhum botão.
        if (change.Property == IsVisibleProperty && IsVisible) Dispatcher.UIThread.Post(() => Scroller.Focus(), DispatcherPriority.Loaded);
    }

    private void ShowSeries(SeriesReportViewModel? series)
    {
        if (_series is not null) _series.PropertyChanged -= OnSeriesChanged;
        _series = series;
        if (_series is not null) _series.PropertyChanged += OnSeriesChanged;
        Scroller.Offset = default;
        ShowSeasons();
    }

    /// <summary>Sem nome, a série inteira mudou (foi atualizada).</summary>
    private void OnSeriesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(SeriesReportViewModel.SelectedSeason)) ShowSeasons();
    }

    /// <summary>
    /// Fora de ligações: ao receber outra lista, o seletor escolhe a primeira temporada por conta própria, e uma ligação de duas vias a gravaria na série.
    /// </summary>
    private void ShowSeasons()
    {
        if (_series is null || _showingSeasons) return;
        _showingSeasons = true;
        foreach (var picker in new SelectingItemsControl[] { Tabs, List })
        {
            picker.ItemsSource = _series.AllSeasons;
            picker.SelectedItem = _series.SelectedSeason;
        }
        _showingSeasons = false;
        ChoosePicker();
    }

    private void OnSeasonChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (!_showingSeasons && _series is not null && ((SelectingItemsControl)sender!).SelectedItem is SeasonReportViewModel season) _series.SelectedSeason = season;
    }

    /// <summary>As temporadas lado a lado viram uma lista quando são muitas ou não cabem na largura.</summary>
    private void ChoosePicker()
    {
        if (_series is null) return;
        var width = _series.AllSeasons.Sum(s => s.IsSpecials ? SpecialsTab : SeasonTab);
        TabsPanel.IsVisible = !_series.UseSeasonList && width + Summary <= Bounds.Width - 48;
        ListPanel.IsVisible = !TabsPanel.IsVisible;
    }

    /// <summary>O véu da arte acompanha o texto, para ele ser legível até o fim.</summary>
    private void ReportTextRight()
    {
        if (!IsEffectivelyVisible || DataContext is not CollectionViewModel collection || TopLevel.GetTopLevel(this) is not { } window) return;
        collection.Art.TextRight = new[] { SeriesTitle, Totals }
            .Where(t => t.IsEffectivelyVisible)
            .Max(t => t.TranslatePoint(new Point(t.Bounds.Width, 0), window)?.X ?? 0);
    }
}
