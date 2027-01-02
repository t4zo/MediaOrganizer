using System.Globalization;
using MediaOrganizer.Core.Collection;

namespace MediaOrganizer.App.ViewModels;

/// <summary>Como a prateleira "Próximos episódios" diz o dia e os episódios. Os nomes não dependem do idioma do sistema.</summary>
internal static class ReleaseText
{
    private static readonly string[] Weekdays = ["Domingo", "Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado"];
    private static readonly string[] Months = ["jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez"];

    public static string Day(DateOnly date, DateOnly today) => (date.DayNumber - today.DayNumber) switch
    {
        0 => "Hoje",
        1 => "Amanhã",
        > 1 and < 7 => Weekdays[(int)date.DayOfWeek],
        _ => $"{(date.Day == 1 ? "1º" : date.Day.ToString(CultureInfo.InvariantCulture))} de {Months[date.Month - 1]}",
    };

    public static string Episodes(IReadOnlyList<EpisodeRef> episodes)
    {
        var first = episodes[0];
        if (episodes.Count == 1) return first.Title is { Length: > 0 } title ? $"{first.Code} {title}" : first.Code;

        var inSequence = episodes.Select((e, i) => e.Season == first.Season && e.Episode == first.Episode + i).All(ok => ok);
        return inSequence ? $"{first.Code}–E{episodes[^1].Episode:00}" : $"{first.Code} e mais {episodes.Count - 1}";
    }
}
