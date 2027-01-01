namespace MediaOrganizer.Core.Collection;

/// <summary>A próxima estreia de uma série que ainda não está na pasta, com todos os episódios daquele dia.</summary>
public sealed record NextRelease(DateOnly Date, IReadOnlyList<EpisodeRef> Episodes)
{
    /// <summary>Até quantos dias à frente uma estreia interessa.</summary>
    public const int Days = 30;

    public static NextRelease? Of(SeriesReport report, DateOnly today)
    {
        var days = report.RegularSeasons.SelectMany(s => s.Episodes)
            .Where(e => e.State is EpisodeState.Upcoming or EpisodeState.Missing) // o que sai hoje já conta como exibido
            .Select(e => e.Episode)
            .Where(e => e.AirDate >= today && e.AirDate <= today.AddDays(Days))
            .ToLookup(e => e.AirDate!.Value);
        return days.MinBy(d => d.Key) is { } first ? new NextRelease(first.Key, [.. first]) : null;
    }
}
