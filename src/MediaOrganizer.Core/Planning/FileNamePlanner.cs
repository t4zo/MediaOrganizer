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

    private const string StandardDoubt = "O nome já parece estar no padrão; confira se o trecho removido não faz parte do título.";
    private const string WordDoubt = "Uma palavra do título também é usada em nomes de release; confira antes de aplicar.";
    private const string OtherShowDoubt = "O nome da série neste arquivo é diferente do resto da pasta; confira antes de aplicar.";

    /// <param name="Show">Nome da série no arquivo; <c>null</c> se o arquivo só tem o código do episódio.</param>
    /// <param name="IsStandard">O nome já segue "Série SXXEXX - Título" e não tem tags de release.</param>
    /// <param name="Doubt">Por que o usuário precisa conferir o nome antes de aplicar; <c>null</c> se não há dúvida.</param>
    private sealed record EpisodeName(
        string? Show, int Season, int Episode, int? LastEpisode, string? Title, bool IsStandard = false, string? Doubt = null);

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
    public static ParsedMovie MovieTitle(IReadOnlyList<string> names) => ReadMovie(names).Movie;

    /// <summary>
    /// Vale o primeiro nome já no padrão; senão, o primeiro com ano. Se a pasta e o arquivo trazem ano mas são de obras
    /// diferentes ("Filmes 2023/Oppenheimer.2023"), vale o do arquivo e o usuário confirma.
    /// </summary>
    private static (ParsedMovie Movie, bool NamesDiffer) ReadMovie(IReadOnlyList<string> names)
    {
        var read = names.Select(ReadMovieName).Where(m => m.Movie.Title.Length > 0).ToList();
        var dated = read.Where(m => m.Movie.Year is not null).ToList();
        var differ = dated.Select(m => (TitleKey(m.Movie.Title), m.Movie.Year)).Distinct().Count() > 1;

        // Um nome já no padrão vale como está, mesmo com palavras que parecem tags.
        var standard = differ ? read.FindLast(m => m.IsStandard) : read.Find(m => m.IsStandard);
        var movie = standard.Movie
            ?? (differ ? dated[^1] : dated.FirstOrDefault()).Movie
            ?? read.FirstOrDefault().Movie
            ?? new ParsedMovie(names[0], null);
        return (movie, differ);
    }

    private static (ParsedMovie Movie, bool IsStandard) ReadMovieName(string name)
    {
        if (StandardMovieRegex().Match(name) is { Success: true } standard)
            return (new ParsedMovie(standard.Groups["title"].Value, int.Parse(standard.Groups["year"].ValueSpan, System.Globalization.CultureInfo.InvariantCulture)), true);

        var movie = ReleaseNameParser.ParseMovie(name, keepPunctuation: true);
        return (movie.Year is { } year && !IsPlausible(year) ? new ParsedMovie(WithFutureYear(movie.Title, year), null) : movie, false);
    }

    private static List<RenameItem> SeriesItems(LibraryFolder folder, bool renameSubtitles)
    {
        var names = folder.Videos.ToDictionary(v => v, v => Read(Path.GetFileNameWithoutExtension(v)), StringComparer.Ordinal);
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

            // Um arquivo de outra série no meio da pasta fica com o próprio nome.
            var otherShow = name.Show is { } own && ShowKey(own) != ShowKey(show);
            var baseName = BaseName(Path.GetFileNameWithoutExtension(video), name, otherShow ? name.Show! : show);
            var target = Path.Combine(Path.GetDirectoryName(video)!, baseName + Path.GetExtension(video));
            videoTargets[video] = baseName;

            var item = new RenameItem(ItemKind.Video, video, target, ItemStatus.Ok).WithTarget(target);
            if (item.IsChange && (name.Doubt ?? (otherShow ? OtherShowDoubt : null)) is { } doubt)
            {
                doubtful.Add(baseName);
                item = Doubt(item, doubt);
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
        var (movie, namesDiffer) = ReadMovie(folder.IsLooseFile ? [fileName] : [folder.Name, fileName]);
        var items = RenamePlanner.MovieItems(folder, NameFormatter.MovieBaseName(movie.Title, movie.Year), renameSubtitles);

        // Sem o ano não há como saber onde o título termina: o usuário decide.
        var doubt = namesDiffer ? "A pasta e o arquivo parecem ser de filmes diferentes; confira antes de aplicar."
            : movie.Year is null ? "O nome não traz o ano do filme; confira antes de aplicar."
            : null;
        return doubt is null ? items : [.. items.Select(i => i.IsChange ? Doubt(i, doubt) : i)];
    }

    private static EpisodeName? Read(string name)
    {
        if (ReleaseNameParser.ParseEpisode(name, keepPunctuation: true) is not { } parsed) return null;

        var standard = StandardEpisodeRegex().Match(name);
        var writtenShow = standard.Groups["show"].Value;
        var writtenTitle = standard.Groups["title"].Value;
        var isStandard = standard.Success && !ReleaseNameParser.HasTechnicalTag(writtenShow) &&
                         ReleaseNameParser.WithoutGroup(writtenShow) is var show && (show.Length == 0 || show == writtenShow);

        if (isStandard && !ReleaseNameParser.HasReleaseTag(writtenTitle))
            return new EpisodeName(writtenShow, parsed.Season, parsed.Episode, parsed.LastEpisode, writtenTitle, IsStandard: true);

        var doubt = isStandard && !ReleaseNameParser.IsClearlyRelease(writtenTitle) ? StandardDoubt
            : parsed.TitleIsAmbiguous ? WordDoubt
            : null;
        return new EpisodeName(WithFutureYear(parsed.ShowName, parsed.Year) is { Length: > 0 } ownShow ? ownShow : null,
            parsed.Season, parsed.Episode, parsed.LastEpisode, parsed.EpisodeTitle, Doubt: doubt);
    }

    private static string BaseName(string original, EpisodeName name, string show) =>
        name.IsStandard ? original : NameFormatter.EpisodeBaseName(show, name.Season, name.Episode, name.LastEpisode, name.Title);

    /// <summary>
    /// O nome da série da pasta: o mais comum nos arquivos, com a grafia dos que já estão no padrão ou, sem eles, a da
    /// pasta quando é o mesmo nome ("Dept Q" → "Dept. Q"). Se nenhum arquivo traz o nome, vale o da pasta.
    /// </summary>
    private static string ShowTitle(string folderName, IReadOnlyList<EpisodeName> names)
    {
        var folderShow = FolderShow(folderName);
        var folderKey = ShowKey(folderShow);
        var most = names.Where(n => n.Show is not null).GroupBy(n => ShowKey(n.Show!))
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Key == folderKey)
            .ThenByDescending(g => g.Any(n => n.IsStandard))
            .FirstOrDefault();
        if (most is null) return folderShow;
        if (MostCommon(most.Where(n => n.IsStandard).Select(n => n.Show)) is { } standard) return standard;

        var show = MostCommon(most.Select(n => n.Show))!;
        var folderIsWritten = folderName.Contains(' ', StringComparison.Ordinal) || folderName.IndexOfAny(['.', '_']) < 0;
        return folderIsWritten && MediaMatcher.Normalize(folderName) == MediaMatcher.Normalize(show) ? folderName : show;
    }

    /// <summary>Nome da série pela pasta, sem as tags e sem a temporada ("Breaking.Bad.S01.1080p" → "Breaking Bad").</summary>
    private static string FolderShow(string folderName)
    {
        var parsed = ReleaseNameParser.ParseMovie(folderName, keepPunctuation: true);
        var show = SeasonSuffixRegex().Replace(WithFutureYear(parsed.Title, parsed.Year), "");
        return show.Length > 0 ? show : folderName;
    }

    /// <summary>Compara nomes de série sem diferenciar grafia, pontuação ou o ano ("Doctor Who (2005)" = "doctor.who").</summary>
    private static string ShowKey(string show)
    {
        var year = TrailingYearRegex().Match(show);
        var hasYear = year.Success && IsPlausible(int.Parse(year.Groups["year"].ValueSpan, System.Globalization.CultureInfo.InvariantCulture));
        return TitleKey(hasYear ? show[..year.Index] : show);
    }

    private static string TitleKey(string title) => MediaMatcher.Normalize(title).Replace(" ", "", StringComparison.Ordinal);

    private static string? MostCommon(IEnumerable<string?> values) =>
        values.OfType<string>().GroupBy(v => v, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).FirstOrDefault()
            ?.GroupBy(v => v, StringComparer.Ordinal).OrderByDescending(g => g.Count()).First().Key;

    /// <summary>"Blade Runner 2099": um ano que ainda não chegou faz parte do título.</summary>
    private static bool IsPlausible(int year) => year <= DateTime.Now.Year + 1;

    private static string WithFutureYear(string title, int? year) => year is { } y && !IsPlausible(y) ? $"{title} {y}" : title;

    private static RenameItem Doubt(RenameItem item, string message) =>
        item with { Status = ItemStatus.Warning, Message = message, NeedsConfirmation = true };

    // "Série S01E01 - Título", "Série S04E01-E02 - A & B", "Série S01E03" (o "-" antes do código é de outro padrão)
    [GeneratedRegex(@"^(?<show>.*[^\s-]) S\d{2}E\d{2,3}(?:-E\d{2,3})?(?: - (?<title>\S.*))?$")]
    private static partial Regex StandardEpisodeRegex();

    // "Filme (Ano)"
    [GeneratedRegex(@"^(?<title>\S.*) \((?<year>(?:19|20)\d{2})\)$")]
    private static partial Regex StandardMovieRegex();

    // "Dark Matter (2024)", "Dark Matter 2024"; o ano sozinho é o nome ("1923")
    [GeneratedRegex(@"[\s(\[]+(?<year>(?:19|20)\d{2})[)\]]?$")]
    private static partial Regex TrailingYearRegex();

    // "Breaking Bad S01", "Breaking Bad - Season 1", "Dark - 1ª Temporada (completa)"
    [GeneratedRegex(@"[\s\-–(\[,]+(?:S\d{1,2}|(?:Seasons?|Temporadas?|Temp\.?)\s?\d{1,2}|\d{1,2}\s?(?:ª|a|st|nd|rd|th)\s(?:Temporada|Season))\b.*$", RegexOptions.IgnoreCase)]
    private static partial Regex SeasonSuffixRegex();
}
