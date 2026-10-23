using System.Buffers.Binary;
using System.Text;
using MediaOrganizer.Core.Subtitles;

namespace MediaOrganizer.Core.Tests;

/// <summary>Áudio sintético a 16 kHz: chiado baixo de fundo e "falas" (dois tons com sílabas a 4 Hz) nos trechos pedidos.</summary>
internal static class SyntheticAudio
{
    public static short[] Render(IEnumerable<SubtitleCue> speech, TimeSpan length, int seed = 1)
    {
        var random = new Random(seed);
        var samples = new short[(int)(length.TotalSeconds * SpeechDetector.SampleRate)];
        for (var i = 0; i < samples.Length; i++) samples[i] = (short)((random.NextDouble() - 0.5) * 200);

        foreach (var cue in speech)
        {
            var from = (int)(cue.Start.TotalSeconds * SpeechDetector.SampleRate);
            var to = Math.Min(samples.Length, (int)(cue.End.TotalSeconds * SpeechDetector.SampleRate));
            for (var i = from; i < to; i++)
            {
                var t = (double)(i - from) / SpeechDetector.SampleRate;
                var syllables = 0.65 + 0.35 * Math.Sin(2 * Math.PI * 4 * t);
                var voice = Math.Sin(2 * Math.PI * 300 * t) + 0.5 * Math.Sin(2 * Math.PI * 900 * t);
                samples[i] = (short)Math.Clamp(samples[i] + 6000 * syllables * voice, short.MinValue, short.MaxValue);
            }
        }
        return samples;
    }

    /// <summary>A voz de cada fala começa um pouco depois do início da legenda, como nos episódios reais.</summary>
    public static List<SubtitleCue> SpeechOf(IEnumerable<SubtitleCue> subtitle, double lagSeconds = 0.2) =>
        [.. subtitle.Select(c => new SubtitleCue(c.Start + TimeSpan.FromSeconds(lagSeconds), c.End))];

    public static byte[] Pcm(short[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        for (var i = 0; i < samples.Length; i++) BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * 2), samples[i]);
        return bytes;
    }

    public static TimeSpan LengthOf(IEnumerable<SubtitleCue> cues) => cues.Max(c => c.End) + TimeSpan.FromSeconds(5);
}

public sealed class SpeechDetectorTests
{
    private static SubtitleCue Cue(double start, double end) => new(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end));

    [Fact]
    public void FindsEachBurstOfSpeech()
    {
        var speech = Enumerable.Range(0, 12).Select(i => Cue(5 + i * 3.5, 5 + i * 3.5 + 1.8)).ToList();

        var detected = SpeechDetector.Detect(SyntheticAudio.Render(speech, TimeSpan.FromSeconds(50)));

        Assert.Equal(speech.Count, detected.Count);
        foreach (var (expected, actual) in speech.Zip(detected))
        {
            Assert.InRange((actual.Start - expected.Start).TotalMilliseconds, -60, 60);
            Assert.InRange((actual.End - expected.End).TotalMilliseconds, -60, 60);
        }
    }

    [Fact]
    public void JoinsShortPausesAndDropsClicks()
    {
        List<SubtitleCue> speech = [Cue(5, 7), Cue(7.15, 9), Cue(12, 12.1), Cue(15, 17), Cue(20, 22), Cue(25, 27)];

        var detected = SpeechDetector.Detect(SyntheticAudio.Render(speech, TimeSpan.FromSeconds(32)));

        Assert.Equal(4, detected.Count);
        Assert.InRange(detected[0].Start.TotalSeconds, 4.94, 5.06);
        Assert.InRange(detected[0].End.TotalSeconds, 8.94, 9.06);
        Assert.InRange(detected[1].Start.TotalSeconds, 14.94, 15.06);
    }

    [Fact]
    public void SilenceAndSteadyNoiseHaveNoSpeech()
    {
        Assert.Empty(SpeechDetector.Detect(new short[SpeechDetector.SampleRate * 30]));
        Assert.Empty(SpeechDetector.Detect(SyntheticAudio.Render([], TimeSpan.FromSeconds(30))));
    }

    [Fact]
    public void ChunksSplitInTheMiddleOfASampleGiveTheSameResult()
    {
        var samples = SyntheticAudio.Render(SyntheticSubtitles.Episode(seed: 4, count: 20), TimeSpan.FromSeconds(130));
        var pcm = SyntheticAudio.Pcm(samples);

        var detector = new SpeechDetector();
        for (var offset = 0; offset < pcm.Length; offset += 1001) detector.Add(pcm.AsSpan(offset, Math.Min(1001, pcm.Length - offset)));

        Assert.Equal(SpeechDetector.Detect(samples), detector.Finish());
        Assert.Equal(130, detector.Processed.TotalSeconds, 2);
    }
}

public sealed class SpeechCompareTests
{
    private static readonly List<SubtitleCue> Subtitle = SyntheticSubtitles.Episode(seed: 1, count: 80);
    private static readonly IReadOnlyList<SubtitleCue> Speech =
        SpeechDetector.Detect(SyntheticAudio.Render(SyntheticAudio.SpeechOf(Subtitle), SyntheticAudio.LengthOf(Subtitle)));

    [Fact]
    public void SubtitleOfTheSameVideoIsSyncedWithTheVoice()
    {
        var result = SubtitleSync.CompareWithSpeech(SyntheticSubtitles.Translation(Subtitle, seed: 2), Speech)!;

        Assert.Equal(SyncVerdict.Synced, result.Verdict);
        Assert.InRange(result.Offset.TotalSeconds, -0.15, 0.15);
    }

    [Fact]
    public void ShiftedSubtitleIsDetectedWithTheOffset()
    {
        var result = SubtitleSync.CompareWithSpeech(SyntheticSubtitles.Shift(Subtitle, 2), Speech)!;

        Assert.Equal(SyncVerdict.Shifted, result.Verdict);
        Assert.InRange(result.Offset.TotalSeconds, -2.1, -1.9);
        Assert.NotNull(result.Correction);
    }

    [Fact]
    public void AnotherEpisodeDoesNotMatch()
    {
        var result = SubtitleSync.CompareWithSpeech(SyntheticSubtitles.Episode(seed: 99, count: 80), Speech)!;

        Assert.Equal(SyncVerdict.Mismatch, result.Verdict);
    }

    [Fact]
    public void TheVoiceLagWouldLookLikeAnOffsetAgainstASubtitle()
    {
        // A mesma voz tratada como legenda: os 0,2 s de atraso do início viram diferença medida.
        var asSubtitle = SubtitleSync.Compare(Subtitle, SyntheticAudio.SpeechOf(Subtitle))!;

        Assert.Equal(0.2, asSubtitle.Offset.TotalSeconds, 2);
    }
}

public sealed class FfmpegParsingTests
{
    [Fact]
    public void ParsesTheDurationLine()
    {
        Assert.Equal(new TimeSpan(0, 0, 47, 12, 340), FfmpegRunner.ParseDuration("  Duration: 00:47:12.34, start: 0.000000, bitrate: 2535 kb/s"));
        Assert.Null(FfmpegRunner.ParseDuration("  Duration: N/A, bitrate: N/A"));
        Assert.Null(FfmpegRunner.ParseDuration("Input #0, matroska,webm, from 'x.mkv':"));
    }

    [Fact]
    public void ListsAudioTracksInOrderWithLanguageAndLayout()
    {
        var tracks = FfmpegRunner.ParseAudioTracks([
            "  Stream #0:0(eng): Video: h264 (High), yuv420p(progressive), 1920x1080, 23.98 fps (default)",
            "  Stream #0:1(por): Audio: ac3, 48000 Hz, stereo, fltp, 192 kb/s (default) (forced)",
            "  Stream #0:2[0x2](eng): Audio: aac (LC) (mp4a / 0x6134706D), 48000 Hz, 5.1(side), fltp, 640 kb/s",
            "  Stream #0:3: Audio: opus, 48000 Hz, mono, fltp",
            "  Stream #0:4(por): Subtitle: subrip (srt)",
        ]);

        Assert.Equal([
            new FfmpegAudioTrack(0, "por", "stereo", true),
            new FfmpegAudioTrack(1, "eng", "5.1(side)", false),
            new FfmpegAudioTrack(2, null, "mono", false),
        ], tracks);
        Assert.Equal([false, true, false], tracks.Select(t => t.HasCenter));
        Assert.False(new FfmpegAudioTrack(0, null, "6.1(front)", false).HasCenter);
    }

    [Fact]
    public void PrefersTheOriginalAudioOverADubInTheSubtitleLanguage()
    {
        FfmpegAudioTrack[] tracks = [new(0, "por", "stereo", true), new(1, "eng", "5.1", false)];

        Assert.Equal(1, SubtitleReferenceProvider.ChooseAudioTrack(tracks, ["pt"])!.Index);
        Assert.Equal(0, SubtitleReferenceProvider.ChooseAudioTrack(tracks, ["en"])!.Index);
        Assert.Equal(0, SubtitleReferenceProvider.ChooseAudioTrack([tracks[0]], ["pt"])!.Index);
        Assert.Null(SubtitleReferenceProvider.ChooseAudioTrack([], ["pt"]));
    }
}

/// <summary>ffmpeg falso: sem saída, só lista as faixas (como o de verdade); com "pipe:1", manda o PCM configurado.</summary>
public sealed class FakeFfmpegRunner : IFfmpegRunner
{
    public List<IReadOnlyList<string>> Calls { get; } = [];

    public List<string> Listing { get; } =
    [
        "Input #0, matroska,webm, from 'video.mkv':",
        "  Duration: 00:07:40.00, start: 0.000000, bitrate: 2535 kb/s",
        "  Stream #0:0(eng): Video: h264 (High), yuv420p(progressive), 1920x1080 (default)",
        "  Stream #0:1(por): Audio: ac3, 48000 Hz, stereo, fltp, 192 kb/s (default)",
        "  Stream #0:2(eng): Audio: aac (LC), 48000 Hz, 5.1, fltp",
    ];

    public byte[] Pcm { get; set; } = [];

    public int ExitCode { get; set; }

    public async Task<FfmpegResult> RunAsync(string executable, IReadOnlyList<string> arguments, Func<Stream, CancellationToken, Task> readOutput,
        Action<string>? errorLine, CancellationToken ct)
    {
        Calls.Add(arguments);
        foreach (var line in Listing) errorLine?.Invoke(line);
        if (!arguments.Contains("pipe:1"))
        {
            await readOutput(Stream.Null, ct);
            return new FfmpegResult(1, [.. Listing, "At least one output file must be specified"]);
        }

        if (ExitCode != 0) return new FfmpegResult(ExitCode, [.. Listing, "Error while decoding stream #0:2: Invalid data found"]);
        using var output = new MemoryStream(Pcm);
        await readOutput(output, ct);
        return new FfmpegResult(0, Listing);
    }
}

public sealed class AudioReferenceTests : IDisposable
{
    private static readonly List<SubtitleCue> SubtitleCuesOfVideo = SyntheticSubtitles.Episode(seed: 1, count: 80);

    private readonly TempLibrary _library = new();
    private readonly FakeExtractRunner _mkvRunner = new();
    private readonly FakeFfmpegRunner _ffmpeg = new();
    private readonly FakeSubtitleProvider _provider = new("Fake");
    private readonly string _toolDir;
    private string? _configuredFfmpeg;

    public AudioReferenceTests()
    {
        _toolDir = Path.Combine(_library.Base, "tools");
        Directory.CreateDirectory(_toolDir);
        File.WriteAllBytes(Path.Combine(_toolDir, FfmpegLocator.ExecutableName), [0]);
        _configuredFfmpeg = _toolDir;
        _ffmpeg.Pcm = SyntheticAudio.Pcm(SyntheticAudio.Render(SyntheticAudio.SpeechOf(SubtitleCuesOfVideo), SyntheticAudio.LengthOf(SubtitleCuesOfVideo)));
        _provider.Content = Encoding.UTF8.GetBytes(SyntheticSubtitles.ToSrt(SyntheticSubtitles.Translation(SubtitleCuesOfVideo, seed: 5)));
    }

    public void Dispose() => _library.Dispose();

    private SubtitleReferenceProvider References(bool withFfmpeg = true) =>
        new(_mkvRunner, () => Path.Combine(_library.Base, "sem-mkvtoolnix", "mkvmerge"), Path.Combine(_library.Data.CacheDirectory, "sync-ref"),
            withFfmpeg ? _ffmpeg : null, () => _configuredFfmpeg);

    private string Video() => _library.File("Show/Show S01E01.mkv", 64);

    private static VideoSubtitleState State(string video, params ExistingSubtitle[] existing) =>
        new(video, null, existing, [new SubtitleLanguage("pt-BR")], false, false);

    private static VideoSubtitlePlan Plan(string video, params SubtitleCandidate[] candidates)
    {
        var wanted = new SubtitleLanguage("pt-BR");
        var query = new SubtitleQuery(MediaKind.Series, video, 64, null, 1, "tt0000001", 1, 1, Path.GetFileNameWithoutExtension(video), [wanted]);
        return new VideoSubtitlePlan(State(video), [new SubtitleItem(video, wanted, candidates, SubtitleItemStatus.Found)], query);
    }

    private static SubtitleCandidate Candidate(string id) =>
        new("Fake", id, new SubtitleLanguage("pt-BR"), "Show.S01E01.WEB-DL-GRP", false, true, false, 10, "srt");

    [Fact]
    public void WithoutSubtitlesTheAudioIsTheReference()
    {
        var choice = References().Choose(State(Video()));

        Assert.True(choice.IsAvailable);
        Assert.True(choice.FromAudio);
        Assert.Equal("o áudio do vídeo", choice.Subject);
    }

    [Fact]
    public void AnExistingSubtitleStillComesFirst()
    {
        var video = Video();
        var path = Path.ChangeExtension(video, ".en.srt");
        File.WriteAllText(path, SyntheticSubtitles.ToSrt(SubtitleCuesOfVideo));
        var external = new ExistingSubtitle(new SubtitleLanguage("en"), path, Embedded: false);

        var choice = References().Choose(State(video, external));

        Assert.Equal(external, choice.Source);
        Assert.False(choice.FromAudio);
    }

    [Fact]
    public void WithoutFfmpegTheReasonSaysWhatIsMissing()
    {
        _configuredFfmpeg = Path.Combine(_library.Base, "nada");

        var choice = References().Choose(State(Video()));

        Assert.False(choice.IsAvailable);
        Assert.Contains("ffmpeg", choice.Reason, StringComparison.Ordinal);
        Assert.DoesNotContain("ffmpeg", References(withFfmpeg: false).Choose(State(Video())).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DecodesTheOriginalAudioCenterChannelOnceAndCachesTheSpeech()
    {
        var video = Video();
        var progress = new List<double>();

        var first = await References().LoadAudioAsync(video, [new SubtitleLanguage("pt-BR")], new SyncProgress(progress.Add), TestContext.Current.CancellationToken);
        var second = await References().LoadAudioAsync(video, [new SubtitleLanguage("pt-BR")], null, TestContext.Current.CancellationToken);

        Assert.Equal(2, _ffmpeg.Calls.Count);
        Assert.DoesNotContain("pipe:1", _ffmpeg.Calls[0]);
        var decode = _ffmpeg.Calls[1];
        Assert.Equal("0:a:1", decode[decode.ToList().IndexOf("-map") + 1]);
        Assert.StartsWith("pan=mono|c0=FC,", decode[decode.ToList().IndexOf("-af") + 1], StringComparison.Ordinal);
        Assert.Equal(["-f", "s16le", "-c:a", "pcm_s16le", "pipe:1"], decode.TakeLast(5));

        Assert.True(first.IsAudio);
        Assert.Equal("áudio do vídeo", first.Description);
        Assert.InRange(first.Cues.Count, SubtitleCuesOfVideo.Count * 0.8, SubtitleCuesOfVideo.Count);
        Assert.Equal(first.Cues, second.Cues);
        Assert.Equal(1, progress[^1]);
        Assert.Contains(progress, p => p is > 0.3 and < 0.7);
    }

    [Fact]
    public async Task ChecksCandidatesAgainstTheAudio()
    {
        var video = Video();
        var checker = new SubtitleSyncChecker(new SubtitleProviderSet([_provider], TimeProvider.System), References());

        var report = await checker.CheckAsync(Plan(video, Candidate("good")), null, TestContext.Current.CancellationToken);

        Assert.Null(report.Message);
        Assert.True(report.Reference!.IsAudio);
        Assert.Equal("o áudio do vídeo", report.Reference.Subject);
        Assert.Equal(SyncVerdict.Synced, report.Candidates[0].Result!.Verdict);
    }

    [Fact]
    public async Task ShiftedCandidateIsDetectedAgainstTheAudio()
    {
        _provider.Content = Encoding.UTF8.GetBytes(SyntheticSubtitles.ToSrt(SyntheticSubtitles.Shift(SubtitleCuesOfVideo, -1.5)));
        var checker = new SubtitleSyncChecker(new SubtitleProviderSet([_provider], TimeProvider.System), References());

        var report = await checker.CheckAsync(Plan(Video(), Candidate("early")), null, TestContext.Current.CancellationToken);

        var result = report.Candidates[0].Result!;
        Assert.Equal(SyncVerdict.Shifted, result.Verdict);
        Assert.InRange(result.Offset.TotalSeconds, 1.4, 1.6);
    }

    [Fact]
    public async Task FailedDecodingIsReported()
    {
        _ffmpeg.ExitCode = 1;
        var checker = new SubtitleSyncChecker(new SubtitleProviderSet([_provider], TimeProvider.System), References());

        var report = await checker.CheckAsync(Plan(Video(), Candidate("a")), null, TestContext.Current.CancellationToken);

        Assert.Contains("áudio", report.Message, StringComparison.Ordinal);
        Assert.Contains("Invalid data", report.Message, StringComparison.Ordinal);
        Assert.Empty(_provider.Downloads);
    }

    [Fact]
    public async Task VideoWithoutAudioIsReported()
    {
        _ffmpeg.Listing.RemoveAll(l => l.Contains("Audio:", StringComparison.Ordinal));
        var checker = new SubtitleSyncChecker(new SubtitleProviderSet([_provider], TimeProvider.System), References());

        var report = await checker.CheckAsync(Plan(Video(), Candidate("a")), null, TestContext.Current.CancellationToken);

        Assert.Contains("não tem faixa de áudio", report.Message, StringComparison.Ordinal);
    }

    /// <summary>Progresso síncrono (o <see cref="Progress{T}"/> posta no pool e chegaria depois do fim do teste).</summary>
    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
