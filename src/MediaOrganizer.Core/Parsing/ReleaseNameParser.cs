namespace MediaOrganizer.Core.Parsing;

/// <summary>
/// Interpreta nomes de arquivo no padrão de download
/// (ex.: <c>American.Primeval.S01E01.1080p.10bit.WEBRip.6CH.x265.HEVC-PSA</c>).
/// Recebe o nome <b>sem extensão</b>. As regras estão documentadas em docs/SPEC.md.
/// </summary>
public static partial class ReleaseNameParser
{
    /// <summary>Tags técnicas que marcam o fim do nome útil em um release.</summary>
    internal const string TechnicalTags =
        @"2160p|1440p|1080p|1080i|720p|576p|480p|4k|uhd|10bit|8bit|hdr10\+?|hdr|dv|dovi|sdr|" +
        @"web-?rip|web-?dl|blu-?ray|bdrip|brrip|bdremux|remux|hdtv|dvdrip|dvd|hdrip|" +
        @"x264|x265|h[ .]?264|h[ .]?265|hevc|avc|xvid|av1|" +
        @"aac\d?|ac3|eac3|ddp?\d?|dd\+|dts(?:-hd)?|truehd|atmos|flac|opus|mp3|\dch|" +
        @"repack\d?|proper|internal|dublado|legendado|" +
        @"amzn|nf|dsnp|hmax|atvp|pcok|pmtp";

    /// <summary>Palavras de edição: são tags em episódios/filmes, mas fazem parte do título de especiais ("Pilot Extended").</summary>
    internal const string EditionTags = "extended|unrated|remastered|imax";

    internal const string ReleaseTags = TechnicalTags + "|" + EditionTags;

    /// <summary>Tags que também são palavras comuns: seguidas de mais texto, fazem parte do título ("The Internal Investigation").</summary>
    private const string WordTags = "proper|internal|dvd|opus|atmos|" + EditionTags;

    /// <summary>Idiomas usados nos nomes de release.</summary>
    private const string Languages =
        "german|french|italian|spanish|english|portuguese|hindi|korean|japanese|russian|polish|swedish|danish|dutch|nordic|latino|castellano";

    /// <summary>
    /// Idiomas e fontes que sobram no fim do título, antes das tags ("Pilot DUAL" + "1080p"). Fora das combinações
    /// ("Dual Audio", "German DL"), só valem escritos como nos releases: "Dual" e "German" também são títulos.
    /// </summary>
    private const string ReleaseWords =
        @"WEB(?:[\s-]?(?:DL|Rip))?|(?i:(?:dual|multi|" + Languages + @")[\s-]?(?:audio|áudio|dl|subs?))|" +
        "DUAL|MULT[Ii]|DL|HULU|iT|iP|READNFO|SUBBED|DUBBED|NACIONAL|VOSTFR|TRUEFRENCH|PT-BR|" +
        "GERMAN|FRENCH|[Ii]TAL[Ii]AN|SPAN[Ii]SH|ENGL[Ii]SH|PORTUGUESE|H[Ii]ND[Ii]|KOREAN|JAPANESE|RUSS[Ii]AN|POL[Ii]SH|" +
        "SWED[Ii]SH|DAN[Ii]SH|DUTCH|NORD[Ii]C|LAT[Ii]NO|CASTELLANO";

    /// <summary>Converte separadores de release em espaços. Pontos entre dígitos ("1.23.45") são preservados.</summary>
    public static string NormalizeSeparators(string name)
    {
        var text = DotSeparatorRegex().Replace(name, " ").Replace('_', ' ');
        return MultiSpaceRegex().Replace(text, " ").Trim();
    }

    /// <summary>
    /// Como <see cref="NormalizeSeparators"/>, mas mantém a pontuação do título. Se o código do episódio está entre
    /// espaços ("Série - S01E01 - Título"), nenhum ponto é separador; senão, ficam os pontos no fim de uma palavra
    /// ("Mr. Robot"), as reticências e as siglas ("S.O.S."). Usada quando o nome do arquivo é a fonte do título.
    /// </summary>
    public static string NormalizeSeparatorsKeepingPunctuation(string name)
    {
        if (SpacedMarkerRegex().IsMatch(name)) return MultiSpaceRegex().Replace(name, " ").Trim();

        var text = WordRegex().Replace(name.Replace('_', ' '), word =>
            AcronymRegex().IsMatch(word.Value) ? word.Value : InnerDotRegex().Replace(word.Value, " "));
        return MultiSpaceRegex().Replace(text, " ").Trim();
    }

    /// <summary>Extrai temporada/episódio. Retorna <c>null</c> quando o nome não tem marcador de episódio.</summary>
    public static ParsedEpisode? ParseEpisode(string fileNameWithoutExtension) => ParseEpisode(fileNameWithoutExtension, keepPunctuation: false);

    /// <param name="fileNameWithoutExtension">Nome do arquivo, sem extensão.</param>
    /// <param name="keepPunctuation">
    /// O nome do arquivo é a fonte do título: preserva a pontuação (ver <see cref="NormalizeSeparatorsKeepingPunctuation"/>),
    /// tira o "[Grupo]" do início e as palavras de release do fim, e não corta o título em uma tag que também é palavra.
    /// </param>
    public static ParsedEpisode? ParseEpisode(string fileNameWithoutExtension, bool keepPunctuation)
    {
        var text = Normalize(fileNameWithoutExtension, keepPunctuation);

        var match = SeasonEpisodeRegex().Match(text);
        if (!match.Success) match = CrossFormatRegex().Match(text);
        if (!match.Success) match = EpisodeOnlyRegex().Match(text);
        if (!match.Success) return null;

        var season = match.Groups["s"].Success ? ToInt(match.Groups["s"].ValueSpan) : 1;
        var episode = ToInt(match.Groups["e"].ValueSpan);
        int? lastEpisode = match.Groups["e2"].Success ? ToInt(match.Groups["e2"].ValueSpan) : null;
        if (lastEpisode <= episode) lastEpisode = null;

        var beforeCode = text[..match.Index];
        var afterCode = text[(match.Index + match.Length)..];

        if (!keepPunctuation)
        {
            var (show, year) = SplitYear(TrimSeparators(beforeCode), TrimSeparators);
            return new ParsedEpisode(show, year, season, episode, lastEpisode, CleanTitle(afterCode));
        }

        var (writtenShow, writtenYear) = SplitYear(TrimKeepingBrackets(WithoutGroup(beforeCode)), TrimKeepingBrackets);
        var (useful, wordInTitle) = CutKeepingWords(afterCode, yearEndsTitle: false);
        var (title, isReleaseWord) = WithoutReleaseWords(useful);
        return new ParsedEpisode(writtenShow, writtenYear, season, episode, lastEpisode, title) { TitleIsAmbiguous = wordInTitle || isReleaseWord };
    }

    /// <summary>Extrai título e ano de um filme ("Inception.2010.1080p.BluRay" → "Inception", 2010).</summary>
    public static ParsedMovie ParseMovie(string nameWithoutExtension) => ParseMovie(nameWithoutExtension, keepPunctuation: false);

    /// <param name="nameWithoutExtension">Nome do arquivo ou da pasta, sem extensão.</param>
    /// <param name="keepPunctuation">O nome é a fonte do título (ver <see cref="ParseEpisode(string, bool)"/>).</param>
    public static ParsedMovie ParseMovie(string nameWithoutExtension, bool keepPunctuation)
    {
        if (keepPunctuation && MovieGroupRegex().Match(nameWithoutExtension) is { Success: true } group &&
            ParseMovie(nameWithoutExtension[group.Length..], keepPunctuation) is { Title.Length: > 0 } withoutGroup)
            return withoutGroup;

        var normalized = Normalize(nameWithoutExtension, keepPunctuation);
        var text = keepPunctuation ? CutKeepingWords(normalized, yearEndsTitle: true).Text : CutAtReleaseTags(normalized);

        // O ano é o último ano plausível que não esteja no início ("2001 A Space Odyssey 1968").
        var years = YearRegex().Matches(text).Where(m => m.Index > 0).ToList();
        if (years.Count == 0)
            return new ParsedMovie(keepPunctuation ? WithoutReleaseWords(text).Title ?? TrimKeepingBrackets(text) : TrimSeparators(text), null);

        var yearMatch = years[^1];
        var beforeYear = text[..yearMatch.Index];
        var title = keepPunctuation ? TrimKeepingBrackets(beforeYear) : TrimSeparators(beforeYear);
        return new ParsedMovie(title, ToInt(yearMatch.Groups["y"].ValueSpan));
    }

    /// <summary>
    /// Texto útil de um especial sem número ("Breaking.Bad.-.Pilot.Extended.720p" → "Pilot Extended"):
    /// normaliza, corta nas tags técnicas e remove o nome da série do início (qualquer um dos informados).
    /// </summary>
    /// <returns>O texto, ou <c>null</c> se não sobrar nada.</returns>
    public static string? ParseSpecialTitle(string nameWithoutExtension, IEnumerable<string?> showNames)
    {
        var text = NormalizeSeparators(nameWithoutExtension);
        var tag = TechnicalTagRegex().Match(text);
        text = TrimSeparators(tag.Success ? text[..tag.Index] : text);

        foreach (var show in showNames.OfType<string>().Select(NormalizeSeparators).Where(s => s.Length > 0).OrderByDescending(s => s.Length))
        {
            if (text.StartsWith(show, StringComparison.OrdinalIgnoreCase))
            {
                text = TrimSeparators(text[show.Length..]);
                break;
            }
        }

        return text.Length == 0 ? null : text;
    }

    /// <summary>Remove tudo a partir da primeira tag técnica (o "-GRUPO" do release vem depois dela e cai junto).</summary>
    internal static string CutAtReleaseTags(string text)
    {
        var tag = ReleaseTagRegex().Match(text);
        if (tag.Success) text = text[..tag.Index];
        return TrimSeparators(text);
    }

    /// <summary>
    /// Corte usado quando o nome é a fonte do título. Uma tag que também é palavra ("Internal", "Proper") só corta se
    /// depois dela não houver mais palavras até a próxima tag de verdade.
    /// </summary>
    /// <param name="yearEndsTitle">Em filmes, uma tag depois do ano nunca faz parte do título.</param>
    /// <returns>O texto útil e se ficou a dúvida entre palavra do título e tag.</returns>
    private static (string Text, bool IsAmbiguous) CutKeepingWords(string text, bool yearEndsTitle)
    {
        var isAmbiguous = false;
        var tags = FileTitleTagRegex().Matches(text);
        for (var i = 0; i < tags.Count; i++)
        {
            var tag = tags[i];
            if (IsWordTag(tag) && !(yearEndsTitle && YearRegex().Matches(text[..tag.Index]).Any(y => y.Index > 0)))
            {
                var next = tags.Skip(i + 1).FirstOrDefault(t => !IsWordTag(t));
                var between = text[(tag.Index + tag.Length)..(next?.Index ?? text.Length)];
                var isGroup = next is null && ReleaseGroupRegex().IsMatch(between);
                if (!isGroup && ReleaseWordRegex().Replace(between, " ").Any(char.IsLetter))
                {
                    isAmbiguous = true;
                    continue;
                }
                isAmbiguous |= next is null; // sem nenhuma tag de verdade no nome, pode ser a última palavra do título
            }
            return (text[..tag.Index], isAmbiguous);
        }
        return (text, isAmbiguous);
    }

    /// <summary>Remove idiomas e fontes do fim do título. Se ele for só isso ("Dual"), não há título, mas fica a dúvida.</summary>
    private static (string? Title, bool IsAmbiguous) WithoutReleaseWords(string text)
    {
        var title = TrimKeepingBrackets(text);
        for (var previous = ""; previous != title;)
        {
            previous = title;
            title = TrimKeepingBrackets(ReleaseWordSuffixRegex().Replace(title, ""));
        }

        if (title.Length == 0) return (null, false);
        return OnlyReleaseWordRegex().IsMatch(title) ? (null, true) : (title, false);
    }

    /// <summary>
    /// Tira do nome da série o grupo ou site entre colchetes do início ("[SubsPlease] Frieren"). Se só houver o grupo, o
    /// arquivo não traz o nome da série; depois do primeiro grupo, "[Oshi no Ko]" já é o nome.
    /// </summary>
    internal static string WithoutGroup(string show)
    {
        var text = show.Trim();
        var isFirst = true;
        while (GroupPrefixRegex().Match(text) is { Success: true } group && (isFirst || group.Length < text.Length))
        {
            text = text[group.Length..];
            isFirst = false;
        }
        return text;
    }

    /// <summary>O texto tem alguma tag técnica ou de edição?</summary>
    internal static bool HasReleaseTag(string text) => FileTitleTagRegex().IsMatch(text);

    /// <summary>O texto tem uma tag que não é também uma palavra comum ("1080p", mas não o "Extended" de "Extended Family")?</summary>
    internal static bool HasTechnicalTag(string text) => FileTitleTagRegex().Matches(text).Any(t => !IsWordTag(t));

    /// <summary>
    /// As tags do texto são mesmo de release (uma resolução ou mais de uma tag)? Uma tag isolada também pode ser
    /// uma palavra do título ("Proper", "The DVD").
    /// </summary>
    internal static bool IsClearlyRelease(string text) => ResolutionRegex().IsMatch(text) || FileTitleTagRegex().Count(text) > 1;

    private static bool IsWordTag(Match tag) => WordTagRegex().IsMatch(tag.ValueSpan);

    private static string Normalize(string name, bool keepPunctuation) =>
        keepPunctuation ? NormalizeSeparatorsKeepingPunctuation(name) : NormalizeSeparators(name);

    private static string? CleanTitle(string rest)
    {
        var title = CutAtReleaseTags(rest);
        return title.Length == 0 ? null : title;
    }

    private static (string Show, int? Year) SplitYear(string show, Func<string, string> trim)
    {
        var match = TrailingYearRegex().Match(show);
        if (!match.Success || match.Index == 0) return (show, null);
        return (trim(show[..match.Index]), ToInt(match.Groups["y"].ValueSpan));
    }

    private static int ToInt(ReadOnlySpan<char> digits) => int.Parse(digits, System.Globalization.CultureInfo.InvariantCulture);

    private static readonly char[] Separators = [' ', '-', '–', '_', '.', '[', '(', ','];

    private static string TrimSeparators(string text) => text.Trim(Separators);

    /// <summary>Como <see cref="TrimSeparators"/>, mas não separa um par de colchetes ou parênteses do título ("[REC] 2", "(500) Days").</summary>
    private static string TrimKeepingBrackets(string text)
    {
        var trimmed = TrimSeparators(text);
        var start = text.Length - text.TrimStart(Separators).Length;
        if (start == 0 || trimmed.Length == 0) return trimmed;

        var open = text[start - 1];
        var close = open switch { '[' => trimmed.IndexOf(']'), '(' => trimmed.IndexOf(')'), _ => -1 };
        if (close < 0) return trimmed;
        var reopened = trimmed.IndexOf(open);
        return reopened < 0 || reopened > close ? open + trimmed : trimmed;
    }

    // "S01E01", "S04E01-E02", "S01E01E02", "S01 E01"
    [GeneratedRegex(@"\bS(?<s>\d{1,2})\s?E(?<e>\d{1,3})(?:\s?-?\s?E(?<e2>\d{1,3}))?\b", RegexOptions.IgnoreCase)]
    private static partial Regex SeasonEpisodeRegex();

    // "1x01"
    [GeneratedRegex(@"\b(?<s>\d{1,2})x(?<e>\d{2,3})\b", RegexOptions.IgnoreCase)]
    private static partial Regex CrossFormatRegex();

    // "E01" ou "Ep 01" sem temporada (minisséries como Band of Brothers)
    [GeneratedRegex(@"\b(?:E|Ep)\s?(?<e>\d{1,3})\b", RegexOptions.IgnoreCase)]
    private static partial Regex EpisodeOnlyRegex();

    [GeneratedRegex(@"[\(\[]?\b(?:" + ReleaseTags + @")\b", RegexOptions.IgnoreCase)]
    private static partial Regex ReleaseTagRegex();

    [GeneratedRegex(@"[\(\[]?\b(?:" + TechnicalTags + @")\b", RegexOptions.IgnoreCase)]
    private static partial Regex TechnicalTagRegex();

    // Tags de um nome que é a fonte do título: também outras resoluções ("540p") e "10bits".
    [GeneratedRegex(@"[\(\[]?\b(?:" + ReleaseTags + @"|\d{3,4}[pi]|(?:8|10|12)bits)\b", RegexOptions.IgnoreCase)]
    private static partial Regex FileTitleTagRegex();

    [GeneratedRegex(@"^[\(\[]?(?:" + WordTags + ")$", RegexOptions.IgnoreCase)]
    private static partial Regex WordTagRegex();

    // Palavras de release em qualquer lugar do trecho entre duas tags
    [GeneratedRegex(@"\b(?:" + ReleaseWords + "|(?i:" + WordTags + @"))\b")]
    private static partial Regex ReleaseWordRegex();

    [GeneratedRegex(@"(?:^|[\s(\[]+)(?:" + ReleaseWords + @")[)\]]?$")]
    private static partial Regex ReleaseWordSuffixRegex();

    [GeneratedRegex("^(?:dual|multi|" + Languages + ")$", RegexOptions.IgnoreCase)]
    private static partial Regex OnlyReleaseWordRegex();

    // "-GRUPO" colado na última tag
    [GeneratedRegex(@"^-\S+$")]
    private static partial Regex ReleaseGroupRegex();

    // "[SubsPlease] ", "[ACESSE COMANDO.TO]."
    [GeneratedRegex(@"^\[[^\[\]]+\][\s._-]*")]
    private static partial Regex GroupPrefixRegex();

    // Em filmes, o que vem depois do grupo começa com letra: "[REC] 2" e "[REC] 2007" são o título.
    [GeneratedRegex(@"^\s*\[[^\[\]]+\][\s._-]*(?=\p{L}|\[)")]
    private static partial Regex MovieGroupRegex();

    [GeneratedRegex(@"[\(\[]?(?<y>(?:19|20)\d{2})[\)\]]?$")]
    private static partial Regex TrailingYearRegex();

    [GeneratedRegex(@"[\(\[]?\b(?<y>(?:19|20)\d{2})\b[\)\]]?")]
    private static partial Regex YearRegex();

    [GeneratedRegex(@"(?<!\d)\.|\.(?!\d)")]
    private static partial Regex DotSeparatorRegex();

    [GeneratedRegex(@"\S+")]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"\sS\d{1,2}E\d{1,3}(?:-?E\d{1,3})?(?:\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex SpacedMarkerRegex();

    // "S.O.S.", "E.T."
    [GeneratedRegex(@"^\W*(?:\p{L}\.){2,}\p{L}?\W*$")]
    private static partial Regex AcronymRegex();

    // Ponto que separa partes de uma palavra; ficam os entre dígitos ("1.23.45"), no fim ("Mr.") e as reticências.
    [GeneratedRegex(@"(?<![\d.])\.(?=[^.])|(?<!\.)\.(?=[^\d.])")]
    private static partial Regex InnerDotRegex();

    [GeneratedRegex(@"\b\d{3,4}[pi]\b", RegexOptions.IgnoreCase)]
    private static partial Regex ResolutionRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultiSpaceRegex();
}
