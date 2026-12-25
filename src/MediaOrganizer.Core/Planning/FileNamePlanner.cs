using MediaOrganizer.Core.Metadata;
using MediaOrganizer.Core.Naming;
using MediaOrganizer.Core.Parsing;
using MediaOrganizer.Core.Scanning;

namespace MediaOrganizer.Core.Planning;

/// <summary>
/// Gera o plano de renomeação sem o TMDb, só com o que está nos nomes dos arquivos e da pasta.
/// Um nome que já está no padrão nunca é piorado: fica como está ou, na dúvida, começa desmarcado.
/// </summary>
public static partial class FileNamePlanner
{
    public const string Notice = "Títulos tirados dos nomes dos arquivos, sem conferir no TMDb.";

    /// <param name="Show">Nome da série no arquivo; <c>null</c> se o arquivo só tem o código do episódio.</param>
    /// <param name="IsStandard">O nome já segue "Série SXXEXX - Título" e não tem tags de release.</param>
    /// <param name="IsDoubtful">Já segue o padrão, mas uma palavra do título também é tag ("Proper", "The DVD").</param>
    private sealed record EpisodeName(
        string? Show, int Season, int Episode, int? LastEpisode, string? Title, bool IsStandard = false, bool IsDoubtful = false);

    public static FolderPlan Plan(LibraryFolder folder, bool renameSubtitles)
    {
        var items = folder.Kind == MediaKind.Series ? SeriesItems(folder, renameSubtitles) : MovieItems(folder, renameSubtitles);
        var checkedItems = ConflictDetector.Apply(items);
        return new FolderPlan(folder, null, LowConfidence: false, checkedItems, FolderPlan.StatusFor(checkedItems, lowConfidence: false), Notice)
        {
            TitlesFromFiles = true,
        };
    }

    /// <summary>Novo nome (sem extensão) de um episódio isolado, ou <c>null</c> se não há marcador de episódio.</summary>
    public static string? EpisodeBaseName(string nameWithoutExtension) =>
        Read(nameWithoutExtension) is { } name ? BaseName(nameWithoutExtension, name, name.Show ?? "") : null;

    /// <summary>Título e ano de um filme pelos nomes da pasta e do arquivo, nessa ordem de preferência.</summary>
    public static ParsedMovie MovieTitle(IReadOnlyList<string> names)
    {
        // Um nome já no padrão vale como está, mesmo com palavras que parecem tags.
        foreach (var name in names)
        {
            if (StandardMovieRegex().Match(name) is { Success: true } standard)
                return new ParsedMovie(standard.Groups["title"].Value, int.Parse(standard.Groups["year"].ValueSpan, System.Globalization.CultureInfo.InvariantCulture));
        }

        var parsed = names.Select(n => ReleaseNameParser.ParseMovie(n, keepPunctuation: true)).Select(m =>
                m.Year is { } year && !IsPlausible(year) ? new ParsedMovie($"{m.Title} {year}", null) : m)
            .Select(m => m with { Title = WithoutSource(m.Title) ?? "" })
            .Where(m => m.Title.Length > 0)
            .ToList();
        return parsed.Find(m => m.Year is not null) ?? parsed.FirstOrDefault() ?? new ParsedMovie(names[0], null);
    }

    private static List<RenameItem> SeriesItems(LibraryFolder folder, bool renameSubtitles)
    {
        var names = folder.Videos.ToDictionary(v => v, v => Read(Path.GetFileNameWithoutExtension(v)), StringComparer.OrdinalIgnoreCase);
        var show = ShowTitle(folder.Name, [.. names.Values.OfType<EpisodeName>()]);

        var items = new List<RenameItem>();
        var videoTargets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var doubtful = new List<string>();

        foreach (var video in folder.Videos)
        {
            if (names[video] is not { } name)
            {
                items.Add(new RenameItem(ItemKind.Video, video, video, ItemStatus.Skipped, "Temporada/episódio não identificado no nome."));
                continue;
            }

            var baseName = BaseName(Path.GetFileNameWithoutExtension(video), name, show);
            var target = Path.Combine(Path.GetDirectoryName(video)!, baseName + Path.GetExtension(video));
            videoTargets[video] = baseName;

            var item = new RenameItem(ItemKind.Video, video, target, ItemStatus.Ok).WithTarget(target);
            if (item.IsChange && name.IsDoubtful)
            {
                doubtful.Add(baseName);
                item = Doubt(item, "O nome já parece estar no padrão; confira se o trecho removido não faz parte do título.");
            }
            else if (item.IsChange && name.Title is null)
            {
                item = item with { Status = ItemStatus.Warning, Message = "O arquivo não traz o título do episódio; renomeado sem título." };
            }
            items.Add(item);
        }

        if (renameSubtitles)
        {
            // A legenda acompanha o vídeo: se ele começa desmarcado, ela também.
            items.AddRange(SubtitleMatcher.Plan(videoTargets, folder.Subtitles).Select(s =>
                s.IsChange && doubtful.Exists(d => Path.GetFileName(s.TargetPath).StartsWith(d + ".", StringComparison.OrdinalIgnoreCase))
                    ? Doubt(s, "Marque junto com o vídeo.")
                    : s));
        }
        return items;
    }

    private static List<RenameItem> MovieItems(LibraryFolder folder, bool renameSubtitles)
    {
        var fileName = Path.GetFileNameWithoutExtension(folder.Videos[0]);
        var movie = MovieTitle(folder.IsLooseFile ? [fileName] : [folder.Name, fileName]);
        var items = RenamePlanner.MovieItems(folder, NameFormatter.MovieBaseName(movie.Title, movie.Year), renameSubtitles);

        // Sem o ano não há como saber onde o título termina: o usuário decide.
        return movie.Year is not null ? items
            : [.. items.Select(i => i.IsChange ? Doubt(i, "O nome não traz o ano do filme; confira antes de aplicar.") : i)];
    }

    private static EpisodeName? Read(string name)
    {
        var standard = StandardEpisodeRegex().Match(name);
        var isStandard = standard.Success && !ReleaseNameParser.HasReleaseTag(standard.Groups["show"].Value);
        var writtenTitle = standard.Groups["title"].Value;

        if (ReleaseNameParser.ParseEpisode(name, keepPunctuation: true) is not { } parsed) return null;

        if (isStandard && !ReleaseNameParser.HasReleaseTag(writtenTitle))
            return new EpisodeName(standard.Groups["show"].Value, parsed.Season, parsed.Episode, parsed.LastEpisode, writtenTitle, IsStandard: true);

        var show = parsed.Year is { } year && !IsPlausible(year) ? $"{parsed.ShowName} {year}" : parsed.ShowName;
        return new EpisodeName(show.Length == 0 ? null : show, parsed.Season, parsed.Episode, parsed.LastEpisode,
            parsed.EpisodeTitle is { } title ? WithoutSource(title) : null,
            IsDoubtful: isStandard && !ReleaseNameParser.IsClearlyRelease(writtenTitle));
    }

    private static string BaseName(string original, EpisodeName name, string show) =>
        name.IsStandard ? original : NameFormatter.EpisodeBaseName(show, name.Season, name.Episode, name.LastEpisode, name.Title);

    /// <summary>
    /// Um só nome de série para a pasta toda: o dos arquivos que já estão no padrão; senão o mais comum nos arquivos,
    /// com a grafia da pasta quando é o mesmo nome ("Dept Q" → "Dept. Q"); sem nenhum, o nome da pasta.
    /// </summary>
    private static string ShowTitle(string folderName, IReadOnlyList<EpisodeName> names)
    {
        if (MostCommon(names.Where(n => n.IsStandard).Select(n => n.Show)) is { } standard) return standard;

        if (MostCommon(names.Select(n => n.Show)) is not { } show)
            return ReleaseNameParser.ParseMovie(folderName, keepPunctuation: true).Title is { Length: > 0 } title ? title : folderName;

        var folderIsWritten = folderName.Contains(' ', StringComparison.Ordinal) || folderName.IndexOfAny(['.', '_']) < 0;
        return folderIsWritten && MediaMatcher.Normalize(folderName) == MediaMatcher.Normalize(show) ? folderName : show;
    }

    private static string? MostCommon(IEnumerable<string?> values) =>
        values.OfType<string>().GroupBy(v => v, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).FirstOrDefault()
            ?.GroupBy(v => v, StringComparer.Ordinal).OrderByDescending(g => g.Count()).First().Key;

    /// <summary>"Blade Runner 2099": um ano que ainda não chegou faz parte do título.</summary>
    private static bool IsPlausible(int year) => year <= DateTime.Now.Year + 1;

    /// <summary>Remove a fonte que sobra antes das tags ("Pilot WEB" + "x264"): "WEB" sozinho também é palavra, então não é tag.</summary>
    private static string? WithoutSource(string title)
    {
        var text = SourceSuffixRegex().Replace(title, "").TrimEnd(' ', '-', '(', '[');
        return text.Length == 0 ? null : text;
    }

    private static RenameItem Doubt(RenameItem item, string message) =>
        item with { Status = ItemStatus.Warning, Message = message, NeedsConfirmation = true };

    // "Série S01E01 - Título", "Série S04E01-E02 - A & B", "Série S01E03" (o "-" antes do código é de outro padrão)
    [GeneratedRegex(@"^(?<show>.*[^\s-]) S\d{2}E\d{2,3}(?:-E\d{2,3})?(?: - (?<title>\S.*))?$")]
    private static partial Regex StandardEpisodeRegex();

    // "Filme (Ano)"
    [GeneratedRegex(@"^(?<title>\S.*) \((?<year>(?:19|20)\d{2})\)$")]
    private static partial Regex StandardMovieRegex();

    [GeneratedRegex(@"(?:^|[\s(\[]+)WEB(?:[\s-]?(?:DL|Rip))?$")]
    private static partial Regex SourceSuffixRegex();
}
