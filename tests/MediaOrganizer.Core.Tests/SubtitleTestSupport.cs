using System.Globalization;
using System.Text;
using MediaOrganizer.Core.Subtitles;

namespace MediaOrganizer.Core.Tests;

/// <summary>Site de legendas falso: responde por episódio e idioma, conta downloads e pode esgotar a cota.</summary>
public sealed class FakeSubtitleProvider(string name) : ISubtitleProvider
{
    private readonly Dictionary<(int Episode, string Language), List<SubtitleCandidate>> _results = [];

    public string Name { get; } = name;
    public bool IsConfigured { get; set; } = true;
    public int? RemainingDownloads { get; set; }
    public int? QuotaAfter { get; set; }
    public byte[] Content { get; set; } = Encoding.UTF8.GetBytes("1\n00:00:01,000 --> 00:00:02,000\nOlá\n");

    /// <summary>Quais buscas têm resposta; sem ele, todas.</summary>
    public Func<SubtitleQuery, bool>? Knows { get; set; }

    /// <summary>Conteúdo por opção; sem ele, todas trazem <see cref="Content"/>.</summary>
    public Func<SubtitleCandidate, byte[]>? ContentFor { get; set; }

    /// <summary>Segura os downloads até ser completado, para ver a tela no meio deles.</summary>
    public TaskCompletionSource? HoldDownloads { get; set; }

    public List<SubtitleQuery> Searches { get; } = [];
    public List<string> Downloads { get; } = [];

    public FakeSubtitleProvider Has(int episode, string language, bool hash = false, bool idMatch = true, string release = "Show.S01E01.WEB-DL-GRP",
        bool hi = false, bool forced = false)
    {
        var key = (episode, language);
        if (!_results.TryGetValue(key, out var list)) _results[key] = list = [];
        list.Add(new SubtitleCandidate(Name, $"{Name}-{episode}-{language}-{list.Count}", new SubtitleLanguage(language, forced, hi), release, hash, idMatch, false, 10));
        return this;
    }

    public Task<IReadOnlyList<SubtitleCandidate>> SearchAsync(SubtitleQuery query, CancellationToken ct)
    {
        Searches.Add(query);
        if (Knows?.Invoke(query) == false) return Task.FromResult<IReadOnlyList<SubtitleCandidate>>([]);
        IReadOnlyList<SubtitleCandidate> found = [.. query.Languages.SelectMany(l => _results.GetValueOrDefault((query.Episode ?? 0, l.Code), []))
            .Where(c => query.Languages.Any(l => l.SameKind(c.Language)))];
        return Task.FromResult(found);
    }

    public async Task<SubtitleFile> DownloadAsync(SubtitleCandidate candidate, SubtitleQuery query, CancellationToken ct)
    {
        if (QuotaAfter is { } limit && Downloads.Count >= limit)
            throw new SubtitleProviderException(Name, SubtitleProviderError.QuotaExceeded, $"Cota diária do {Name} esgotada.");
        Downloads.Add(candidate.ProviderId);
        if (HoldDownloads is { } hold) await hold.Task.WaitAsync(ct);
        return new SubtitleFile(ContentFor?.Invoke(candidate) ?? Content, "srt");
    }
}

/// <summary>Legendas sintéticas: falas de 1 a 4 s com pausas de 0,2 a 6 s, como num episódio de ~45 min.</summary>
internal static class SyntheticSubtitles
{
    public static List<SubtitleCue> Episode(int seed, int count = 600)
    {
        var random = new Random(seed);
        var cues = new List<SubtitleCue>();
        var time = 5.0;
        for (var i = 0; i < count; i++)
        {
            time += 0.2 + random.NextDouble() * 5.8;
            var duration = 1 + random.NextDouble() * 3;
            cues.Add(new SubtitleCue(TimeSpan.FromSeconds(time), TimeSpan.FromSeconds(time + duration)));
            time += duration;
        }
        return cues;
    }

    /// <summary>Mesmas falas, como numa tradução: bordas um pouco diferentes e algumas falas juntadas.</summary>
    public static List<SubtitleCue> Translation(IReadOnlyList<SubtitleCue> source, int seed)
    {
        var random = new Random(seed);
        var cues = new List<SubtitleCue>();
        for (var i = 0; i < source.Count; i++)
        {
            var start = source[i].Start;
            var end = source[i].End;
            if (i + 1 < source.Count && random.NextDouble() < 0.1 && (source[i + 1].Start - end).TotalSeconds < 1) end = source[++i].End;
            cues.Add(new SubtitleCue(start + Jitter(random), end + Jitter(random)));
        }
        return cues;
    }

    public static List<SubtitleCue> Shift(IEnumerable<SubtitleCue> cues, double seconds) =>
        [.. cues.Select(c => new SubtitleCue(c.Start + TimeSpan.FromSeconds(seconds), c.End + TimeSpan.FromSeconds(seconds)))];

    public static List<SubtitleCue> Scale(IEnumerable<SubtitleCue> cues, double factor) =>
        [.. cues.Select(c => new SubtitleCue(c.Start * factor, c.End * factor))];

    public static string ToSrt(IEnumerable<SubtitleCue> cues)
    {
        var text = new StringBuilder();
        var n = 1;
        foreach (var cue in cues)
        {
            text.Append(CultureInfo.InvariantCulture, $"{n++}\r\n{Time(cue.Start)} --> {Time(cue.End)}\r\nFala {n}\r\n\r\n");
        }
        return text.ToString();
    }

    private static string Time(TimeSpan t) => t.ToString(@"hh\:mm\:ss\,fff", CultureInfo.InvariantCulture);

    private static TimeSpan Jitter(Random random) => TimeSpan.FromMilliseconds(random.Next(-150, 151));
}
