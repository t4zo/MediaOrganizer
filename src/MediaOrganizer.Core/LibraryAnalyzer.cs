using System.Net;
using System.Net.Sockets;
using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.Parsing;
using MediaOrganizer.Core.Planning;
using MediaOrganizer.Core.Scanning;
using MediaOrganizer.Core.State;

namespace MediaOrganizer.Core;

/// <param name="Offline">
/// Não acessa a rede: usa as respostas do TMDb já guardadas no cache e, sem elas, os títulos dos nomes dos arquivos.
/// </param>
public sealed record AnalyzeOptions(bool RenameSubtitles, bool Force, bool Offline = false);

/// <summary>
/// Orquestra o fluxo Scan → (fingerprint) → Match → Plan para cada pasta da biblioteca.
/// É a fachada usada pela interface.
/// </summary>
public sealed class LibraryAnalyzer(MediaMatcher matcher, RenamePlanner planner, SettingsStore settings, ProcessedStore processed)
{
    private const int MaxParallelFolders = 4;

    private readonly MediaMatcher _cachedMatcher = matcher.CacheOnly();
    private readonly RenamePlanner _cachedPlanner = planner.CacheOnly();

    public LibraryScanner CreateScanner() =>
        new(settings.Current.IgnoredFolders, new JunkDetector(settings.Current.JunkPatterns), settings.Current.IncludeSpecials);

    public IReadOnlyList<LibraryFolder> Scan(string root, MediaKind kind) => CreateScanner().Scan(root, kind);

    /// <summary>Analisa as pastas em paralelo e devolve cada plano assim que fica pronto.</summary>
    public IAsyncEnumerable<FolderPlan> AnalyzeAsync(IReadOnlyList<LibraryFolder> folders, AnalyzeOptions options, CancellationToken ct = default)
    {
        var connection = new Connection();
        return AsyncParallel.StreamAsync(folders, MaxParallelFolders, (folder, token) => AnalyzeFolderAsync(folder, options, null, connection, token), ct);
    }

    /// <summary>Analisa uma pasta. Com <paramref name="chosen"/>, usa a correspondência escolhida pelo usuário.</summary>
    public Task<FolderPlan> AnalyzeFolderAsync(LibraryFolder folder, AnalyzeOptions options, MediaCandidate? chosen, CancellationToken ct) =>
        AnalyzeFolderAsync(folder, options, chosen, new Connection(), ct);

    /// <summary>
    /// Conexão com o TMDb durante uma análise. Quando uma pasta esgota as retentativas sem resposta (ou só com erros do
    /// servidor), as seguintes usam só o cache, em vez de cada uma esperar tudo de novo.
    /// </summary>
    private sealed class Connection
    {
        private volatile bool _lost;

        public bool IsLost => _lost;

        public void Lose() => _lost = true;
    }

    private async Task<FolderPlan> AnalyzeFolderAsync(
        LibraryFolder folder, AnalyzeOptions options, MediaCandidate? chosen, Connection connection, CancellationToken ct)
    {
        if (folder.Videos.Count == 0)
            return FolderPlan.Failed(folder, FolderStatus.NoChanges, "Nenhum vídeo nesta pasta.");

        var knownId = settings.GetMatch(folder.MatchKey);
        if (chosen is null && !options.Force && knownId is not null &&
            processed.Get(folder.Key) is { } entry && entry.TmdbId == knownId && processed.IsUnchanged(folder))
        {
            // Sem consultar o TMDb: lista os arquivos como estão, só para exibição.
            IReadOnlyList<RenameItem> unchanged =
            [
                .. folder.Videos.Select(v => new RenameItem(ItemKind.Video, v, v, ItemStatus.Unchanged)),
                .. folder.Subtitles.Select(s => new RenameItem(ItemKind.Subtitle, s, s, ItemStatus.Unchanged)),
            ];
            return new FolderPlan(folder, null, false, unchanged, FolderStatus.AlreadyProcessed,
                "Nada foi alterado desde o último processamento.") { SavedArt = await SavedArtAsync(folder.Kind, entry, ct).ConfigureAwait(false) };
        }

        try
        {
            if (options.Offline)
                return await PlanFromCacheAsync(folder, options, ct).ConfigureAwait(false) ?? FileNamePlanner.Plan(folder, options.RenameSubtitles);

            var plan = await PlanFromTmdbAsync(folder, options, chosen, cacheOnly: connection.IsLost, ct).ConfigureAwait(false);
            return plan ?? FolderPlan.Failed(folder, FolderStatus.NotFound,
                "Não encontrado no TMDb. Use \"Alterar correspondência\" para buscar manualmente.");
        }
        catch (Exception e) when (e is HttpRequestException or SocketException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            if (e is TmdbUnreachableException or HttpRequestException { StatusCode: >= HttpStatusCode.InternalServerError }) connection.Lose();
            return FolderPlan.Failed(folder, FolderStatus.TmdbUnavailable, $"Falha ao consultar o TMDb: {e.Message}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return FolderPlan.Failed(folder, FolderStatus.Error, $"Erro de acesso aos arquivos: {e.Message}");
        }
    }

    /// <summary>Imagens de uma pasta já processada. Registros antigos não as têm: usa a resposta do TMDb no cache, se houver.</summary>
    private async Task<MediaArt?> SavedArtAsync(MediaKind kind, ProcessedEntry entry, CancellationToken ct)
    {
        if (entry.PosterPath is not null || entry.BackdropPath is not null) return new MediaArt(entry.PosterPath, entry.BackdropPath);
        try
        {
            return (await _cachedMatcher.GetDetailsAsync(kind, entry.TmdbId, ct).ConfigureAwait(false))?.Art;
        }
        catch (Exception e) when (e is TmdbUnreachableException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Identifica a pasta no TMDb e planeja com os títulos oficiais.</summary>
    /// <returns>O plano, ou <c>null</c> se a obra não foi encontrada.</returns>
    private async Task<FolderPlan?> PlanFromTmdbAsync(
        LibraryFolder folder, AnalyzeOptions options, MediaCandidate? chosen, bool cacheOnly, CancellationToken ct)
    {
        var (match, plans) = cacheOnly ? (_cachedMatcher, _cachedPlanner) : (matcher, planner);
        var knownId = settings.GetMatch(folder.MatchKey);

        var found = chosen is not null ? new MatchResult(chosen, LowConfidence: false)
            : knownId is { } id && await match.GetDetailsAsync(folder.Kind, id, ct).ConfigureAwait(false) is { } known ? new MatchResult(known, false)
            : await FindMatchAsync(match, folder, ct).ConfigureAwait(false);
        if (found is null) return null;

        if (chosen is not null) settings.SetMatch(folder.MatchKey, chosen.Id);

        var plan = folder.Kind == MediaKind.Series
            ? await plans.PlanSeriesAsync(folder, found.Candidate, found.LowConfidence, options.RenameSubtitles, ct).ConfigureAwait(false)
            : RenamePlanner.PlanMovie(folder, found.Candidate, found.LowConfidence, options.RenameSubtitles);

        if (!found.LowConfidence && knownId != found.Candidate.Id) settings.SetMatch(folder.MatchKey, found.Candidate.Id);
        if (cacheOnly) return plan with { TitlesFromCache = true };

        if (plan.Status == FolderStatus.NoChanges && !folder.IsLooseFile) processed.MarkProcessed(folder, found.Candidate.Id, found.Candidate.Art);
        return plan;
    }

    /// <summary>
    /// Títulos oficiais sem rede, se tudo o que a pasta precisa já está no cache. Uma correspondência incerta não
    /// serve: sem conexão, o usuário não teria como procurar outra.
    /// </summary>
    private async Task<FolderPlan?> PlanFromCacheAsync(LibraryFolder folder, AnalyzeOptions options, CancellationToken ct)
    {
        try
        {
            return await PlanFromTmdbAsync(folder, options, chosen: null, cacheOnly: true, ct).ConfigureAwait(false) is { LowConfidence: false } plan
                ? plan
                : null;
        }
        catch (TmdbUnreachableException)
        {
            return null;
        }
    }

    /// <summary>
    /// Depois de aplicar: a correspondência acompanha a pasta (o nome dela é a chave) e, se todas as mudanças foram
    /// aplicadas com títulos atuais do TMDb, grava o fingerprint para que a próxima análise informe "nada foi alterado".
    /// </summary>
    /// <returns>A chave da pasta no estado final (muda quando um filme ganha pasta/novo nome), ou <c>null</c> se o filme solto não foi movido.</returns>
    public string? RecordApplied(FolderPlan plan, IReadOnlyCollection<RenameItem> applied)
    {
        if (plan.Match is not null) settings.SetMatch(plan.Folder.MatchKey, plan.Match.Id);

        var folderPath = plan.Folder.IsLooseFile
            ? Path.GetDirectoryName(applied.FirstOrDefault(i => i.Kind == ItemKind.Video)?.TargetPath)
            : applied.FirstOrDefault(i => i.Kind == ItemKind.Folder)?.TargetPath ?? plan.Folder.Path;
        if (folderPath is null) return null;

        var rescanned = CreateScanner().ScanFolder(plan.Folder.Kind, plan.Folder.RootPath, folderPath);
        // Com títulos dos arquivos o plano não tem correspondência, mas o usuário pode já ter escolhido uma.
        if (settings.GetMatch(plan.Folder.MatchKey) is { } id && rescanned.MatchKey != plan.Folder.MatchKey) settings.SetMatch(rescanned.MatchKey, id);

        var appliedSources = applied.Select(i => i.SourcePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var isComplete = plan.Items.Where(i => i.IsChange).All(i => appliedSources.Contains(i.SourcePath));
        if (isComplete && plan.Match is not null && !plan.TitlesFromCache) processed.MarkProcessed(rescanned, plan.Match.Id, plan.Match.Art);
        return rescanned.Key;
    }

    public void ForgetProcessed(IEnumerable<string> folderKeys) => processed.Remove(folderKeys);

    /// <summary>
    /// Correspondência da pasta para as telas Coleção e Legendas: a memorizada ou, sem ela, a mesma busca da tela
    /// Organizar. Só uma correspondência confiável é memorizada e usada; incerta, devolve a mensagem para "Identificar".
    /// </summary>
    /// <returns>O id do TMDb, ou <c>null</c> com o motivo.</returns>
    public async Task<(int? Id, string? Message)> ResolveMatchAsync(LibraryFolder folder, CancellationToken ct)
    {
        if (settings.GetMatch(folder.MatchKey) is { } id) return (id, null);
        if (folder.Videos.Count == 0) return (null, "Nenhum vídeo nesta pasta.");

        var match = await FindMatchAsync(matcher, folder, ct).ConfigureAwait(false);
        if (match is null) return (null, "Não encontrado no TMDb. Use \"Identificar\" para buscar manualmente.");
        if (match.LowConfidence)
            return (null, $"Não foi possível identificar com certeza (talvez \"{match.Candidate.DisplayName}\"). Use \"Identificar\" para confirmar.");

        settings.SetMatch(folder.MatchKey, match.Candidate.Id);
        return (match.Candidate.Id, null);
    }

    private static Task<MatchResult?> FindMatchAsync(MediaMatcher matcher, LibraryFolder folder, CancellationToken ct)
    {
        var (folderTitle, folderYear) = CleanName(folder.Name);

        if (folder.Kind == MediaKind.Movie)
        {
            var fromFolder = ReleaseNameParser.ParseMovie(folder.Name);
            var fromFile = ReleaseNameParser.ParseMovie(Path.GetFileNameWithoutExtension(folder.Videos[0]));
            return matcher.FindAsync(MediaKind.Movie, [fromFolder.Title, fromFile.Title], fromFolder.Year ?? fromFile.Year, ct);
        }

        var parsed = folder.Videos
            .Select(v => ReleaseNameParser.ParseEpisode(Path.GetFileNameWithoutExtension(v)))
            .OfType<ParsedEpisode>()
            .ToList();
        var fileShow = MostCommon(parsed.Select(p => p.ShowName).Where(s => s.Length > 0));
        var fileYear = MostCommon(parsed.Select(p => p.Year).Where(y => y.HasValue));

        return matcher.FindAsync(MediaKind.Series, [folderTitle, fileShow ?? ""], folderYear ?? fileYear, ct);
    }

    private static (string Title, int? Year) CleanName(string name)
    {
        var parsed = ReleaseNameParser.ParseMovie(name);
        return (parsed.Title.Length > 0 ? parsed.Title : name, parsed.Year);
    }

    private static T? MostCommon<T>(IEnumerable<T> values) =>
        values.GroupBy(v => v).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
}
