using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.App.Services;
using MediaOrganizer.Core;
using MediaOrganizer.Core.Collection;
using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.State;

namespace MediaOrganizer.App.ViewModels;

public enum CollectionFilter
{
    All,
    Incomplete,
    Complete,
    NoMatch,
}

/// <summary>Página com uma vista aberta por cima da principal, que o Esc fecha.</summary>
public interface IHandlesBack
{
    bool TryGoBack();
}

/// <summary>Tela Coleção: episódios faltando por série e temporada. Uma série aberta ocupa a página no lugar da lista.</summary>
public sealed partial class CollectionViewModel : ObservableObject, IHasPageArt, IHandlesBack
{
    private readonly ShellServices _shell;
    private readonly SettingsStore _settings;
    private readonly LibraryAnalyzer _library;
    private readonly CollectionAnalyzer _analyzer;
    private readonly MediaMatcher _matcher;

    /// <summary>Posição da série aberta na ordem visível. Se ela sair do filtro, é o lugar que outra ocupou.</summary>
    private int _openIndex;

    public CollectionViewModel(ShellServices shell, SettingsStore settings, LibraryAnalyzer library, CollectionAnalyzer analyzer,
        MediaMatcher matcher, ImageLoader images)
    {
        _shell = shell;
        _settings = settings;
        _library = library;
        _analyzer = analyzer;
        _matcher = matcher;
        Art = new PageArt(images);
        LibraryPath = settings.Current.LastKind == MediaKind.Series ? settings.Current.LastLibraryPath ?? "" : "";
    }

    public PageArt Art { get; }

    public ObservableCollection<SeriesReportViewModel> Series { get; } = [];

    /// <summary>As séries que passam pelo filtro e pela busca.</summary>
    public ObservableCollection<SeriesReportViewModel> VisibleSeries { get; } = [];

    /// <summary>Prateleira "Para completar": incompletas e com problema.</summary>
    public ObservableCollection<SeriesReportViewModel> ToComplete { get; } = [];
    public ObservableCollection<SeriesReportViewModel> Completed { get; } = [];

    public IReadOnlyList<string> FilterOptions { get; } = ["Todas as séries", "Incompletas", "Completas", "Sem correspondência"];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand), nameof(RefreshAllCommand), nameof(RefreshCurrentCommand))]
    public partial string LibraryPath { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BackCommand), nameof(RefreshCurrentCommand))]
    public partial SeriesReportViewModel? OpenSeries { get; private set; }

    /// <summary>O cartão que recebe o foco ao voltar da série.</summary>
    public SeriesReportViewModel? LastOpened { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowShelves))]
    public partial int FilterIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowShelves))]
    public partial string SearchText { get; set; } = "";

    /// <summary>Com filtro ou busca, uma grade única toma o lugar das prateleiras.</summary>
    public bool ShowShelves => FilterIndex == (int)CollectionFilter.All && SearchText.Length == 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand), nameof(RefreshAllCommand), nameof(RefreshCurrentCommand),
        nameof(ExportCsvCommand), nameof(ExportTextCommand))]
    public partial bool IsAnalyzing { get; private set; }

    [ObservableProperty]
    public partial double Progress { get; private set; }

    [ObservableProperty]
    public partial string ProgressText { get; private set; } = "";

    /// <summary>Já há séries para mostrar: elas aparecem durante a verificação, conforme ficam prontas.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCsvCommand), nameof(ExportTextCommand))]
    public partial bool HasResults { get; private set; }

    public int CompleteCount => Series.Count(s => s.IsComplete);
    public int IncompleteCount => Series.Count(s => s.IsIncomplete);
    public int ProblemCount => Series.Count(s => s.IsProblem);
    public int TotalMissing => Series.Sum(s => s.Report.MissingCount);
    public bool HasIncomplete => IncompleteCount > 0;
    public bool HasProblems => ProblemCount > 0;

    public string Summary => TotalMissing == 0
        ? "Nenhum episódio faltando nas séries identificadas."
        : $"{TotalMissing} episódio(s) faltando em {IncompleteCount} série(s)";

    partial void OnLibraryPathChanged(string value) => Clear();

    partial void OnFilterIndexChanged(int value) => RefreshLists();

    partial void OnSearchTextChanged(string value) => RefreshLists();

    [RelayCommand]
    private async Task ChooseFolderAsync()
    {
        if (await _shell.PickFolderAsync("Escolha a pasta de séries", LibraryPath) is { } path) LibraryPath = path;
    }

    private bool CanAnalyze() => !IsAnalyzing && Directory.Exists(LibraryPath);

    [RelayCommand(CanExecute = nameof(CanAnalyze), IncludeCancelCommand = true)]
    private Task AnalyzeAsync(CancellationToken ct) => RunAsync(refresh: false, ct);

    /// <summary>Busca de novo no TMDb, ignorando o cache (novos episódios de séries em exibição).</summary>
    [RelayCommand(CanExecute = nameof(CanAnalyze))]
    private Task RefreshAllAsync() => RunAsync(refresh: true, CancellationToken.None);

    private bool CanRefreshCurrent() => OpenSeries is not null || CanAnalyze();

    /// <summary>F5: com uma série aberta, atualiza só ela; sem, verifica a coleção.</summary>
    [RelayCommand(CanExecute = nameof(CanRefreshCurrent), AllowConcurrentExecutions = true)]
    private async Task RefreshCurrentAsync()
    {
        if (OpenSeries is { } series)
        {
            if (!series.IsBusy) await ReanalyzeAsync(series, refresh: true);
        }
        else if (AnalyzeCommand.CanExecute(null))
        {
            await AnalyzeCommand.ExecuteAsync(null);
        }
    }

    [RelayCommand]
    private void Open(SeriesReportViewModel series)
    {
        OpenSeries = LastOpened = series;
        UpdateOpenPosition();
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back() => OpenSeries = null;

    private bool CanGoBack() => OpenSeries is not null;

    public bool TryGoBack()
    {
        if (!CanGoBack()) return false;
        Back();
        return true;
    }

    [RelayCommand(CanExecute = nameof(CanGoPrevious))]
    private void Previous() => Open(VisibleOrder()[PreviousIndex()]);

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void Next() => Open(VisibleOrder()[NextIndex()]);

    private bool CanGoPrevious() => OpenSeries is not null && PreviousIndex() >= 0;

    private bool CanGoNext() => OpenSeries is not null && NextIndex() < VisibleOrder().Count;

    /// <summary>As séries na ordem em que aparecem na tela.</summary>
    private List<SeriesReportViewModel> VisibleOrder() => ShowShelves ? [.. ToComplete, .. Completed] : [.. VisibleSeries];

    private int PreviousIndex() => _openIndex - 1;

    private int NextIndex() => VisibleOrder().Contains(OpenSeries!) ? _openIndex + 1 : _openIndex;

    private void UpdateOpenPosition()
    {
        if (OpenSeries is not null && VisibleOrder().IndexOf(OpenSeries) is >= 0 and var index) _openIndex = index;
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
    }

    private async Task RunAsync(bool refresh, CancellationToken ct)
    {
        Clear();
        IsAnalyzing = true;
        Progress = 0;
        ProgressText = "Lendo a pasta...";

        try
        {
            var root = LibraryPath;
            var folders = await Task.Run(() => _library.Scan(root, MediaKind.Series), ct);
            if (folders.Count == 0)
            {
                _shell.ShowToast("Nenhuma série encontrada. Cada série deve estar em uma subpasta da pasta escolhida.");
                return;
            }

            var done = 0;
            await foreach (var report in _analyzer.AnalyzeAsync(folders, refresh, ct))
            {
                var vm = new SeriesReportViewModel(report, this);
                Insert(vm);
                done++;
                Progress = done * 100.0 / folders.Count;
                ProgressText = $"Verificando {done} de {folders.Count} — {report.Folder.Name}";
            }

        }
        catch (OperationCanceledException)
        {
            _shell.ShowToast("Verificação cancelada.");
        }
        catch (TmdbAuthenticationException e)
        {
            _shell.ShowToast(e.Message, isError: true, "Abrir configurações", () =>
            {
                _shell.Navigate(Page.Settings);
                return Task.CompletedTask;
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _shell.ShowToast($"Não foi possível ler a pasta: {e.Message}", isError: true);
        }
        finally
        {
            IsAnalyzing = false;
            NotifyTotals();
        }
    }

    private bool CanExport() => HasResults && !IsAnalyzing;

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportCsvAsync() => ExportAsync(CollectionExporter.ToCsv(Reports()), "CSV", "*.csv");

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportTextAsync() => ExportAsync(CollectionExporter.ToText(Reports()), "Texto", "*.txt");

    private async Task ExportAsync(string content, string typeName, string pattern)
    {
        var name = $"episodios-faltando-{DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}{Path.GetExtension(pattern)}";
        try
        {
            if (await _shell.SaveTextFileAsync("Exportar episódios faltando", name, content, typeName, pattern) is { } saved)
                _shell.ShowToast($"Lista exportada para {Path.GetFileName(saved)}.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _shell.ShowToast($"Não foi possível salvar: {e.Message}", isError: true);
        }
    }

    internal async Task IdentifyAsync(SeriesReportViewModel series)
    {
        var dialog = new MatchDialogViewModel(series.Report.Folder, _matcher, series.Report.Show);
        if (await _shell.ShowDialogAsync(dialog) is not { } chosen) return;

        _settings.SetMatch(series.Report.Folder.MatchKey, chosen.Id);
        await ReanalyzeAsync(series, refresh: false);
    }

    internal async Task ReanalyzeAsync(SeriesReportViewModel series, bool refresh)
    {
        series.IsBusy = true;
        try
        {
            var folder = _library.CreateScanner().ScanFolder(MediaKind.Series, series.Report.Folder.RootPath, series.Report.Folder.Path);
            series.Replace(await _analyzer.AnalyzeSeriesAsync(folder, refresh, CancellationToken.None));
        }
        catch (TmdbAuthenticationException e)
        {
            _shell.ShowToast(e.Message, isError: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _shell.ShowToast($"Não foi possível ler a pasta: {e.Message}", isError: true);
        }
        finally
        {
            series.IsBusy = false;
            NotifyTotals();
            RefreshLists();
        }
    }

    internal Task OpenUrlAsync(string url) => _shell.OpenUrlAsync(url);

    private IEnumerable<SeriesReport> Reports() => Series.Select(s => s.Report);

    private void Insert(SeriesReportViewModel series)
    {
        var index = 0;
        while (index < Series.Count && CompareNames(Series[index].Name, series.Name) < 0) index++;
        Series.Insert(index, series);
        HasResults = true;
        RefreshLists();
        NotifyTotals();
    }

    private static int CompareNames(string a, string b) =>
        CultureInfo.CurrentCulture.CompareInfo.Compare(a, b, CompareOptions.IgnoreCase);

    private void RefreshLists()
    {
        CollectionSync.Apply(VisibleSeries, [.. Series.Where(Matches)]);
        CollectionSync.Apply(ToComplete, [.. Series.Where(s => !s.IsComplete)]);
        CollectionSync.Apply(Completed, [.. Series.Where(s => s.IsComplete)]);
        UpdateOpenPosition();
    }

    private bool Matches(SeriesReportViewModel series)
    {
        var byStatus = (CollectionFilter)FilterIndex switch
        {
            CollectionFilter.Incomplete => series.IsIncomplete,
            CollectionFilter.Complete => series.IsComplete,
            CollectionFilter.NoMatch => series.IsProblem,
            _ => true,
        };
        return byStatus && (SearchText.Length == 0 ||
                            series.Name.Contains(SearchText, StringComparison.CurrentCultureIgnoreCase) ||
                            series.FolderName.Contains(SearchText, StringComparison.CurrentCultureIgnoreCase));
    }

    private void Clear()
    {
        Series.Clear();
        OpenSeries = LastOpened = null;
        RefreshLists();
        HasResults = false;
        NotifyTotals();
    }

    private void NotifyTotals()
    {
        OnPropertyChanged(nameof(CompleteCount));
        OnPropertyChanged(nameof(IncompleteCount));
        OnPropertyChanged(nameof(ProblemCount));
        OnPropertyChanged(nameof(TotalMissing));
        OnPropertyChanged(nameof(HasIncomplete));
        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(Summary));
    }
}
