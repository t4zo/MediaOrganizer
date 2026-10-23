using System.Buffers.Binary;

namespace MediaOrganizer.Core.Subtitles;

/// <summary>
/// Acha os trechos com voz num áudio mono 16 kHz (PCM 16 bits), por energia: janelas de 30 ms, limiar adaptativo
/// entre o ruído de fundo e o volume da vizinhança, e trechos curtos juntados ou descartados. É simples (música e
/// efeitos também passam), mas para alinhar com uma legenda basta saber onde há som "de fala" e onde há pausa.
/// Recebe o áudio aos pedaços, para ler a saída do ffmpeg sem guardar o episódio inteiro na memória.
/// </summary>
public sealed class SpeechDetector
{
    public const int SampleRate = 16_000;

    internal const int WindowMilliseconds = 30;
    private const int WindowSamples = SampleRate * WindowMilliseconds / 1000;

    /// <summary>A vizinhança (±15 s) que define o ruído de fundo e o volume, recalculada a cada segundo.</summary>
    private const int BlockWindows = 1000 / WindowMilliseconds;
    private const int ContextBlocks = 15;

    /// <summary>Ruído de fundo e volume: percentis da energia na vizinhança.</summary>
    private const double FloorPercentile = 0.15;
    private const double PeakPercentile = 0.95;

    /// <summary>O limiar fica nesta fração do caminho entre o ruído e o volume (em dB).</summary>
    private const double ThresholdFraction = 0.4;

    /// <summary>Com menos variação que isso na vizinhança (só ruído, ou música contínua), não há como separar fala.</summary>
    private const double MinDynamicRangeDb = 6;

    /// <summary>Abaixo disso é silêncio, qualquer que seja o limiar.</summary>
    private const double SilenceDb = -60;

    /// <summary>Uma vez dentro de um trecho, ele continua até a energia cair este tanto abaixo do limiar.</summary>
    private const double HysteresisDb = 3;

    /// <summary>Pausas mais curtas que isso não separam trechos; trechos mais curtos são descartados.</summary>
    private const int MinGapMilliseconds = 250;
    private const int MinSpeechMilliseconds = 250;

    private readonly List<float> _energies = [];
    private double _sum;
    private int _samples;
    private int? _pendingByte;

    /// <summary>Quanto áudio já foi recebido.</summary>
    public TimeSpan Processed => TimeSpan.FromSeconds((_energies.Count * (double)WindowSamples + _samples) / SampleRate);

    /// <summary>Recebe mais PCM 16 bits little-endian (um pedaço pode terminar no meio de uma amostra).</summary>
    public void Add(ReadOnlySpan<byte> pcm)
    {
        if (pcm.IsEmpty) return;
        if (_pendingByte is { } low)
        {
            AddSample((short)(low | (pcm[0] << 8)));
            _pendingByte = null;
            pcm = pcm[1..];
        }

        var whole = pcm.Length & ~1;
        for (var i = 0; i < whole; i += 2) AddSample(BinaryPrimitives.ReadInt16LittleEndian(pcm[i..]));
        if (whole < pcm.Length) _pendingByte = pcm[^1];
    }

    public void Add(ReadOnlySpan<short> samples)
    {
        foreach (var sample in samples) AddSample(sample);
    }

    /// <summary>Os trechos com voz de tudo o que foi recebido.</summary>
    public IReadOnlyList<SubtitleCue> Finish() => Segment(_energies);

    public static IReadOnlyList<SubtitleCue> Detect(ReadOnlySpan<short> samples)
    {
        var detector = new SpeechDetector();
        detector.Add(samples);
        return detector.Finish();
    }

    private void AddSample(short sample)
    {
        var value = sample / 32768.0;
        _sum += value * value;
        if (++_samples < WindowSamples) return;

        _energies.Add((float)(10 * Math.Log10(_sum / WindowSamples + 1e-10)));
        _sum = 0;
        _samples = 0;
    }

    /// <summary>Energia (dB por janela de 30 ms) → trechos com voz.</summary>
    internal static List<SubtitleCue> Segment(IReadOnlyList<float> energies)
    {
        var thresholds = Thresholds(energies);
        var active = new bool[energies.Count];
        var inside = false;
        for (var i = 0; i < energies.Count; i++)
        {
            var threshold = thresholds[i / BlockWindows];
            inside = !double.IsNaN(threshold) && energies[i] > (inside ? threshold - HysteresisDb : threshold);
            active[i] = inside;
        }

        var segments = new List<(int Start, int End)>();
        for (var i = 0; i < active.Length;)
        {
            if (!active[i])
            {
                i++;
                continue;
            }
            var start = i;
            while (i < active.Length && active[i]) i++;
            if (segments.Count > 0 && (start - segments[^1].End) * WindowMilliseconds < MinGapMilliseconds)
                segments[^1] = (segments[^1].Start, i);
            else
                segments.Add((start, i));
        }

        return [.. segments
            .Where(s => (s.End - s.Start) * WindowMilliseconds >= MinSpeechMilliseconds)
            .Select(s => new SubtitleCue(TimeSpan.FromMilliseconds(s.Start * WindowMilliseconds), TimeSpan.FromMilliseconds(s.End * WindowMilliseconds)))];
    }

    /// <summary>Limiar de cada bloco de 1 s (<see cref="double.NaN"/>: sem fala possível ali).</summary>
    private static double[] Thresholds(IReadOnlyList<float> energies)
    {
        var blocks = (energies.Count + BlockWindows - 1) / BlockWindows;
        var thresholds = new double[blocks];
        var buffer = new List<float>();
        for (var b = 0; b < blocks; b++)
        {
            buffer.Clear();
            var from = Math.Max(0, (b - ContextBlocks) * BlockWindows);
            var to = Math.Min(energies.Count, (b + ContextBlocks + 1) * BlockWindows);
            for (var i = from; i < to; i++) buffer.Add(energies[i]);
            buffer.Sort();

            var floor = buffer[(int)(FloorPercentile * (buffer.Count - 1))];
            var peak = buffer[(int)(PeakPercentile * (buffer.Count - 1))];
            thresholds[b] = peak - floor < MinDynamicRangeDb || peak < SilenceDb
                ? double.NaN
                : Math.Max(SilenceDb, floor + ThresholdFraction * (peak - floor));
        }
        return thresholds;
    }
}
