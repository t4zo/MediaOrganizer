using System.Globalization;
using System.IO.Hashing;
using System.Text;

namespace MediaOrganizer.Core.Subtitles;

/// <summary>
/// Uma legenda que o vídeo já tem, usada como referência de tempo, e os tempos das falas dela; ou, sem
/// <see cref="Source"/>, os trechos com voz do áudio do vídeo.
/// </summary>
public sealed record SyncReference(ExistingSubtitle? Source, IReadOnlyList<SubtitleCue> Cues)
{
    public bool IsAudio => Source is null;

    public string Description => SubtitleReferenceProvider.Describe(Source);

    /// <summary>"a legenda en (arquivo)", "o áudio do vídeo".</summary>
    public string Subject => SubtitleReferenceProvider.Subject(Source);
}

/// <summary>Qual legenda serve de referência para um vídeo (ou o áudio, com <see cref="FromAudio"/>), ou por que nenhuma serve.</summary>
public sealed record SyncReferenceChoice(ExistingSubtitle? Source, string? Reason, bool FromAudio = false)
{
    public bool IsAvailable => Source is not null || FromAudio;

    public string Subject => SubtitleReferenceProvider.Subject(Source);
}

/// <summary>
/// Acha e lê a legenda de referência de um vídeo: um arquivo de texto ao lado do vídeo (em qualquer idioma) ou
/// uma faixa de texto do MKV, extraída com o mkvextract. Faixas de imagem (PGS, VobSub) não servem. Sem legenda
/// de texto utilizável, e com o ffmpeg (<paramref name="ffmpeg"/>), a referência são os trechos com voz do áudio.
/// Os tempos extraídos ficam em cache, porque o mkvextract e o ffmpeg leem o vídeo inteiro.
/// </summary>
public sealed class SubtitleReferenceProvider(IMkvMergeRunner runner, Func<string?> configuredMkvMerge, string cacheDirectory,
    IFfmpegRunner? ffmpeg = null, Func<string?>? configuredFfmpeg = null)
{
    private static readonly FrozenSet<string> TextCodecs = FrozenSet.Create(StringComparer.OrdinalIgnoreCase,
        "S_TEXT/UTF8", "S_TEXT/ASCII", "S_TEXT/ASS", "S_TEXT/SSA", "S_TEXT/WEBVTT", "S_ASS", "S_SSA");

    /// <summary>Muda quando a detecção de voz muda, para não usar trechos detectados pela versão antiga.</summary>
    private const string AudioCacheVersion = "audio-v1";

    /// <summary>Só a faixa de frequência da voz: graves (explosões, trilha) e chiado atrapalham a detecção.</summary>
    private const string VoiceBandFilter = "highpass=f=200,lowpass=f=3500";

    public string? ExtractToolPath => MkvMergeLocator.FindExtract(configuredMkvMerge());

    /// <summary><c>null</c> sem o ffmpeg (ou sem suporte a áudio nesta instância).</summary>
    public string? FfmpegPath => ffmpeg is null ? null : FfmpegLocator.Find(configuredFfmpeg?.Invoke());

    public static bool IsTextCodec(string? codec) => codec is not null && TextCodecs.Contains(codec);

    /// <summary>"en (embutida)", "pt-BR (arquivo)", "áudio do vídeo".</summary>
    public static string Describe(ExistingSubtitle? source) =>
        source is null ? "áudio do vídeo" : source.Language + (source.Embedded ? " (embutida)" : " (arquivo)");

    /// <summary>"a legenda en (embutida)", "o áudio do vídeo".</summary>
    public static string Subject(ExistingSubtitle? source) => (source is null ? "o " : "a legenda ") + Describe(source);

    /// <summary>
    /// Arquivo antes de faixa embutida (não precisa ler o vídeo); legendas completas antes das forçadas, que só
    /// têm poucas falas; sem SDH antes de SDH, cujas descrições de som não são fala. Sem legenda de texto
    /// utilizável, o áudio do vídeo (menos preciso, e lê o vídeo inteiro).
    /// </summary>
    public SyncReferenceChoice Choose(VideoSubtitleState state)
    {
        var usable = state.Existing.Where(e => !e.Language.Forced).ToList();
        var files = usable.Where(e => !e.Embedded && e.Path is not null && SubtitleText.IsText(Path.GetExtension(e.Path)) && File.Exists(e.Path));
        var tracks = usable.Where(e => e.Embedded && e.TrackIndex is not null && IsTextCodec(e.CodecId)).ToList();

        if (files.OrderBy(e => e.Language.HearingImpaired).FirstOrDefault() is { } file) return new SyncReferenceChoice(file, null);

        if (tracks.Count > 0 && ExtractToolPath is not null) return new SyncReferenceChoice(tracks.OrderBy(e => e.Language.HearingImpaired).First(), null);

        if (FfmpegPath is not null) return new SyncReferenceChoice(null, null, FromAudio: true);

        var reason = tracks.Count > 0 ? "Para usar a legenda embutida como referência, instale o MKVToolNix (mkvextract)."
            : state.Existing.Any(e => e.Embedded && !e.Language.Forced) ? "As legendas embutidas no vídeo são imagens (PGS/VobSub): não dá para comparar os tempos."
            : "O vídeo não tem nenhuma legenda para servir de referência.";
        return new SyncReferenceChoice(null, ffmpeg is null ? reason : reason + " Com o ffmpeg, o áudio do vídeo serviria de referência.");
    }

    /// <summary>Lê os tempos da referência escolhida (legenda ou áudio). Falha de leitura, do mkvextract ou do ffmpeg vira <see cref="IOException"/>.</summary>
    public Task<SyncReference> LoadAsync(VideoSubtitleState state, SyncReferenceChoice choice, IProgress<double>? progress, CancellationToken ct) =>
        choice.Source is { } source ? LoadAsync(state.VideoPath, source, progress, ct)
        : choice.FromAudio ? LoadAudioAsync(state.VideoPath, state.Missing, progress, ct)
        : throw new ArgumentException(choice.Reason, nameof(choice));

    /// <summary>Lê os tempos da referência escolhida. Falha de leitura ou do mkvextract vira <see cref="IOException"/>.</summary>
    public async Task<SyncReference> LoadAsync(string videoPath, ExistingSubtitle source, IProgress<double>? progress, CancellationToken ct)
    {
        if (!source.Embedded)
        {
            var bytes = await File.ReadAllBytesAsync(source.Path!, ct).ConfigureAwait(false);
            return new SyncReference(source, SubtitleCues.Parse(bytes));
        }

        var cacheFile = CacheFile(videoPath, source.TrackIndex!.Value.ToString(CultureInfo.InvariantCulture));
        if (ReadCached(cacheFile) is { } cached) return new SyncReference(source, cached);

        var cues = await ExtractAsync(videoPath, source, progress, ct).ConfigureAwait(false);
        WriteCached(cacheFile, cues);
        return new SyncReference(source, cues);
    }

    /// <summary>
    /// Trechos com voz do áudio do vídeo: o ffmpeg decodifica uma faixa de áudio (<see cref="ChooseAudioTrack"/>) e
    /// manda o PCM pelo stdout direto para o <see cref="SpeechDetector"/>, sem arquivo temporário.
    /// Falha do ffmpeg vira <see cref="IOException"/>.
    /// </summary>
    /// <param name="subtitleLanguages">Idiomas das legendas procuradas: a faixa de áudio nesses idiomas costuma ser dublagem.</param>
    public async Task<SyncReference> LoadAudioAsync(string videoPath, IReadOnlyCollection<SubtitleLanguage> subtitleLanguages, IProgress<double>? progress,
        CancellationToken ct)
    {
        var avoid = subtitleLanguages.Select(l => BaseLanguage(l.Code)).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
        var cacheFile = CacheFile(videoPath, AudioCacheVersion + "|" + string.Join(",", avoid));
        if (ReadCached(cacheFile) is { } cached) return new SyncReference(null, cached);

        var cues = await DetectSpeechAsync(videoPath, avoid, progress, ct).ConfigureAwait(false);
        WriteCached(cacheFile, cues);
        return new SyncReference(null, cues);
    }

    /// <summary>
    /// A legenda é a tradução do áudio original: a primeira faixa que não está num idioma das legendas procuradas
    /// (num vídeo dublado com o original, a dublagem costuma vir primeiro), ou a primeira.
    /// </summary>
    internal static FfmpegAudioTrack? ChooseAudioTrack(IReadOnlyList<FfmpegAudioTrack> tracks, IReadOnlyCollection<string> avoidLanguages) =>
        tracks.FirstOrDefault(t => t.Language is not { } language || !avoidLanguages.Contains(BaseLanguage(language), StringComparer.OrdinalIgnoreCase))
        ?? (tracks.Count > 0 ? tracks[0] : null);

    /// <summary>"pt-BR", "por" → "pt"; "und" e desconhecidos ficam como estão.</summary>
    private static string BaseLanguage(string code)
    {
        var normalized = SubtitleLanguages.Normalize(code);
        var dash = normalized.IndexOf('-', StringComparison.Ordinal);
        return dash > 0 ? normalized[..dash] : normalized;
    }

    /// <summary>O ffmpeg só com a entrada lista as faixas no stderr (e sai com erro por não ter saída).</summary>
    private async Task<IReadOnlyList<FfmpegAudioTrack>> ListAudioTracksAsync(string tool, string videoPath, CancellationToken ct)
    {
        var result = await ffmpeg!.RunAsync(tool, ["-nostdin", "-hide_banner", "-i", videoPath], (output, token) => output.CopyToAsync(Stream.Null, token),
            null, ct).ConfigureAwait(false);
        return FfmpegRunner.ParseAudioTracks(result.ErrorLines);
    }

    /// <summary>A faixa, em mono 16 kHz; com canal central, só ele, que é onde fica o diálogo (sem trilha e efeitos dos outros).</summary>
    internal static string[] DecodeArguments(string videoPath, FfmpegAudioTrack track) =>
    [
        "-nostdin", "-hide_banner", "-nostats", "-i", videoPath, "-map", "0:a:" + track.Index.ToString(CultureInfo.InvariantCulture), "-vn", "-sn", "-dn",
        "-af", track.HasCenter ? "pan=mono|c0=FC," + VoiceBandFilter : VoiceBandFilter,
        "-ac", "1", "-ar", SpeechDetector.SampleRate.ToString(CultureInfo.InvariantCulture), "-f", "s16le", "-c:a", "pcm_s16le", "pipe:1",
    ];

    private async Task<IReadOnlyList<SubtitleCue>> DetectSpeechAsync(string videoPath, IReadOnlyCollection<string> avoidLanguages, IProgress<double>? progress,
        CancellationToken ct)
    {
        var tool = FfmpegPath ?? throw new IOException("ffmpeg não encontrado. Instale o ffmpeg ou informe o caminho dele nas Configurações.");
        var detector = new SpeechDetector();
        TimeSpan? duration = null;
        var reported = -1;

        // A duração vem no stderr antes do áudio; o progresso é quanto áudio já passou pelo detector.
        async Task ReadAsync(Stream output, CancellationToken token)
        {
            var buffer = new byte[64 * 1024];
            int read;
            while ((read = await output.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
            {
                detector.Add(buffer.AsSpan(0, read));
                if (progress is null || duration is not { } total || total <= TimeSpan.Zero) continue;
                var percent = (int)Math.Min(99, detector.Processed / total * 100);
                if (percent == reported) continue;
                reported = percent;
                progress.Report(percent / 100.0);
            }
        }

        try
        {
            var track = ChooseAudioTrack(await ListAudioTracksAsync(tool, videoPath, ct).ConfigureAwait(false), avoidLanguages)
                        ?? throw new IOException("O vídeo não tem faixa de áudio.");
            var result = await ffmpeg!.RunAsync(tool, DecodeArguments(videoPath, track), ReadAsync,
                line => duration ??= FfmpegRunner.ParseDuration(line), ct).ConfigureAwait(false);
            if (!result.Succeeded) throw new IOException($"O ffmpeg falhou: {result.ErrorText}");
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new IOException($"Não foi possível executar o ffmpeg: {e.Message}", e);
        }

        progress?.Report(1);
        return detector.Finish();
    }

    private async Task<IReadOnlyList<SubtitleCue>> ExtractAsync(string videoPath, ExistingSubtitle source, IProgress<double>? progress, CancellationToken ct)
    {
        var tool = ExtractToolPath ?? throw new IOException("mkvextract não encontrado. Instale o MKVToolNix ou informe o caminho do mkvmerge nas Configurações.");
        var extension = source.CodecId!.Contains("ASS", StringComparison.OrdinalIgnoreCase) || source.CodecId.Contains("SSA", StringComparison.OrdinalIgnoreCase)
            ? ".ass"
            : source.CodecId.Contains("WEBVTT", StringComparison.OrdinalIgnoreCase) ? ".vtt" : ".srt";
        var temp = Path.Combine(cacheDirectory, "tmp", Guid.NewGuid().ToString("N") + extension);
        Directory.CreateDirectory(Path.GetDirectoryName(temp)!);

        try
        {
            var spec = source.TrackIndex!.Value.ToString(CultureInfo.InvariantCulture) + ":" + temp;
            var result = await runner.RunAsync(tool, ["--gui-mode", videoPath, "tracks", spec], progress, ct).ConfigureAwait(false);
            if (!result.Succeeded || !File.Exists(temp)) throw new IOException($"O mkvextract falhou: {result.ErrorText}");
            return SubtitleCues.Parse(await File.ReadAllBytesAsync(temp, ct).ConfigureAwait(false));
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new IOException($"Não foi possível executar o mkvextract: {e.Message}", e);
        }
        finally
        {
            try
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
            catch (IOException)
            {
            }
        }
    }

    /// <summary>
    /// A chave inclui tamanho e data do vídeo: se ele mudar (remux, outra versão), extrai de novo. <paramref name="part"/>
    /// diz o que foi extraído (o número da faixa, ou o áudio).
    /// </summary>
    private string CacheFile(string videoPath, string part)
    {
        var info = new FileInfo(videoPath);
        var key = $"{Path.GetFullPath(videoPath)}|{info.Length}|{info.LastWriteTimeUtc.Ticks}|{part}";
        var hash = XxHash128.Hash(Encoding.UTF8.GetBytes(key));
        return Path.Combine(cacheDirectory, Convert.ToHexStringLower(hash) + ".txt");
    }

    /// <summary>Uma fala por linha: "início fim" em milissegundos.</summary>
    private static List<SubtitleCue>? ReadCached(string file)
    {
        try
        {
            if (!File.Exists(file)) return null;
            var cues = new List<SubtitleCue>();
            foreach (var line in File.ReadLines(file))
            {
                var parts = line.Split(' ');
                if (parts.Length != 2 ||
                    !long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var start) ||
                    !long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var end))
                    return null;
                cues.Add(new SubtitleCue(TimeSpan.FromMilliseconds(start), TimeSpan.FromMilliseconds(end)));
            }
            return cues;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void WriteCached(string file, IReadOnlyList<SubtitleCue> cues)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllLines(file, cues.Select(c => string.Create(CultureInfo.InvariantCulture,
                $"{(long)c.Start.TotalMilliseconds} {(long)c.End.TotalMilliseconds}")));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
