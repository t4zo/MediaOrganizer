using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.Core.Collection;

namespace MediaOrganizer.App.ViewModels;

/// <summary>Uma série na tela Coleção.</summary>
public sealed partial class SeriesReportViewModel : ObservableObject
{
    private readonly CollectionViewModel _owner;
    private DateOnly _today;

    public SeriesReportViewModel(SeriesReport report, CollectionViewModel owner)
    {
        _owner = owner;
        Report = report;
        AllSeasons = BuildSeasons(report);
        SelectedSeason = Season(null);
    }

    /// <summary>As temporadas regulares e, por último, os especiais.</summary>
    private static IReadOnlyList<SeasonReportViewModel> BuildSeasons(SeriesReport report) =>
        [.. report.RegularSeasons.Append(report.Specials).OfType<SeasonReport>().Select(s => new SeasonReportViewModel(s))];

    /// <summary>A temporada pedida ou, sem ela, a primeira.</summary>
    private SeasonReportViewModel? Season(int? number) =>
        AllSeasons.FirstOrDefault(s => s.Season.Season == number) ?? (AllSeasons is [var first, ..] ? first : null);

    public SeriesReport Report { get; private set; }

    /// <summary>As temporadas regulares e, por último, os especiais.</summary>
    public IReadOnlyList<SeasonReportViewModel> AllSeasons { get; private set; }

    private int RegularCount => AllSeasons.Count(s => !s.IsSpecials);

    [ObservableProperty]
    public partial SeasonReportViewModel? SelectedSeason { get; set; }

    /// <summary>Acima de seis temporadas o seletor não cabe na largura e vira uma lista suspensa.</summary>
    public bool UseSeasonList => RegularCount > 6;

    public string Name => Report.Show?.PreferredTitle ?? Report.Folder.Name;
    public string FolderName => Report.Folder.Name;
    public bool HasShow => Report.Show is not null;

    /// <summary>Por que não há episódios para mostrar.</summary>
    public string? Message => Report.Message ?? (AllSeasons.Count == 0 ? "O TMDb ainda não tem episódios desta série." : null);
    public bool HasMessage => Message is not null;

    public bool IsComplete => Report.Status == CollectionStatus.Complete;
    public bool IsIncomplete => Report.Status == CollectionStatus.Incomplete;
    public bool IsProblem => Report.Status is CollectionStatus.NoMatch or CollectionStatus.Error;
    public bool IsUnmatched => Report.Status == CollectionStatus.NoMatch;
    public bool IsError => Report.Status == CollectionStatus.Error;

    public string StatusText => Report.Status switch
    {
        CollectionStatus.Complete when Report.Aired == 0 => "Aguardando estreia",
        CollectionStatus.Complete => "Completa",
        CollectionStatus.Incomplete => MissingText(Report.MissingCount),
        CollectionStatus.NoMatch => "Sem correspondência",
        _ => "Erro",
    };

    internal static string MissingText(int count) => count == 1 ? "Falta 1" : $"Faltam {count}";

    /// <summary>A situação no cartão: nas completas, o tamanho da série diz mais que "Completa".</summary>
    public string CardText => !IsComplete ? StatusText : Report.Aired switch
    {
        0 => StatusText,
        1 => "1 episódio",
        var aired => $"{aired} episódios",
    };

    public string PresentText => $"{Report.Present} de {Report.Aired}";
    public string InFolderText => $"{Report.Present} na pasta";
    public string TotalsText => Report.Show is not { } show ? StatusText : string.Join(", ", new[]
    {
        show.Year?.ToString(CultureInfo.InvariantCulture),
        RegularCount == 1 ? "1 temporada" : $"{RegularCount} temporadas",
        Report.Aired == 1 ? "1 episódio" : $"{Report.Aired} episódios",
    }.OfType<string>());

    /// <summary>"Hoje", "Amanhã", "Domingo" ou "10 de jan".</summary>
    public string NextDayText => Next is { } next ? ReleaseText.Day(next.Date, _today) : "";

    public string NextEpisodesText => Next is { } next ? ReleaseText.Episodes(next.Episodes) : "";
    public string NextHelpText => $"{NextDayText}, {NextEpisodesText}";

    /// <summary>O que estreia nos próximos dias e ainda não está na pasta.</summary>
    public NextRelease? Next { get; private set; }

    /// <summary>As datas são relativas a hoje, e o app pode ficar aberto de um dia para o outro.</summary>
    internal void SetToday(DateOnly today)
    {
        if (_today == today) return;
        _today = today;
        Next = NextRelease.Of(Report, today);
        foreach (var name in new[] { nameof(Next), nameof(NextDayText), nameof(NextEpisodesText), nameof(NextHelpText) }) OnPropertyChanged(name);
    }

    public double ProgressPercent => Report.Aired == 0 ? 0 : Report.Present * 100.0 / Report.Aired;

    public string? PosterPath => Report.Show?.PosterPath;
    public string? BackdropPath => Report.Show?.BackdropPath;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    internal void Replace(SeriesReport report)
    {
        Report = report;
        var season = SelectedSeason?.Season.Season;
        Next = NextRelease.Of(report, _today);
        AllSeasons = BuildSeasons(report);
        SelectedSeason = Season(season);
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    private Task IdentifyAsync() => _owner.IdentifyAsync(this);

    [RelayCommand]
    private Task RefreshAsync() => _owner.ReanalyzeAsync(this, refresh: true);

    [RelayCommand]
    private Task OpenTmdbAsync() => Report.Show is { } show ? _owner.OpenUrlAsync(show.WebUrl) : Task.CompletedTask;
}

/// <summary>Uma temporada da série aberta, com todos os episódios e a situação de cada um.</summary>
public sealed class SeasonReportViewModel(SeasonReport season)
{
    public SeasonReport Season { get; } = season;

    public IReadOnlyList<EpisodeRowViewModel> Episodes { get; } = [.. season.Episodes.Select(e => new EpisodeRowViewModel(e))];

    public bool IsSpecials => Season.IsSpecials;
    public string Title => IsSpecials ? "Especiais" : $"Temporada {Season.Season}";
    public string SummaryText => Season.Aired == 0 ? "Aguardando estreia" : $"{Season.Present} de {Season.Aired} na pasta";

    public string StateText =>
        Season.Aired == 0 ? "Aguardando estreia"
        : Season.IsNotStarted ? "Não iniciada"
        : Season.IsComplete ? "Completa"
        : SeriesReportViewModel.MissingText(Season.Missing.Count);
}

/// <summary>Uma linha de episódio: número, título, data de exibição e situação.</summary>
public sealed class EpisodeRowViewModel(EpisodeStatus status)
{
    public int Number { get; } = status.Episode.Episode;
    public string Title { get; } = status.Episode.Title ?? "(sem título)";
    public string DateText { get; } = status.Episode.AirDate?.ToString("d", CultureInfo.CurrentCulture) ?? "data a definir";

    public bool IsPresent => status.State == EpisodeState.Present;
    public bool IsPresentNotAired => status.State == EpisodeState.PresentNotAired;
    public bool IsInFolder => IsPresent || IsPresentNotAired;

    /// <summary>Os especiais não contam como falta: a situação deles não chama a atenção.</summary>
    public bool IsMissing => status.State == EpisodeState.Missing && status.Episode.Season != 0;
    public bool IsMuted => !IsInFolder && !IsMissing;

    public string StateText => status.State switch
    {
        EpisodeState.Present => "Na pasta",
        EpisodeState.Missing => "Faltando",
        EpisodeState.Upcoming => "Não exibido",
        _ => "Na pasta",
    };

    public string? StateTip => IsPresentNotAired ? "Está na pasta, mas o TMDb ainda não registra a exibição." : null;
}
