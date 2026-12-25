using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace MediaOrganizer.Core.Subtitles;

/// <param name="ErrorLines">O que o ffmpeg escreveu no stderr (as últimas linhas explicam a falha).</param>
public sealed record FfmpegResult(int ExitCode, IReadOnlyList<string> ErrorLines)
{
    public bool Succeeded => ExitCode == 0;

    public string ErrorText => string.Join(" ", ErrorLines.TakeLast(3));
}

/// <summary>Executa o ffmpeg com a saída (stdout) lida por <c>readOutput</c> enquanto ele roda (os testes usam uma versão falsa).</summary>
public interface IFfmpegRunner
{
    /// <param name="errorLine">Cada linha do stderr, na hora (a duração do vídeo vem no começo).</param>
    Task<FfmpegResult> RunAsync(string executable, IReadOnlyList<string> arguments, Func<Stream, CancellationToken, Task> readOutput,
        Action<string>? errorLine, CancellationToken ct);
}

/// <param name="Index">Posição entre as faixas de áudio (o N de "0:a:N").</param>
/// <param name="Language">Código do arquivo ("eng", "por"), se houver.</param>
/// <param name="Layout">"stereo", "5.1", "5.1(side)"...</param>
public sealed record FfmpegAudioTrack(int Index, string? Language, string? Layout, bool IsDefault)
{
    /// <summary>
    /// Tem canal central (3.0, 5.1, 7.1...), onde fica o diálogo nas mixagens de cinema e TV. Os "(front)" (6.0, 6.1)
    /// trocam o central por dois frontais.
    /// </summary>
    public bool HasCenter => Layout is { Length: > 0 } layout && layout[0] is >= '3' and <= '9' && !layout.Contains("(front)", StringComparison.Ordinal);
}

/// <summary>Processo real do ffmpeg, com argumentos em lista (sem shell).</summary>
public sealed partial class FfmpegRunner : IFfmpegRunner
{
    public async Task<FfmpegResult> RunAsync(string executable, IReadOnlyList<string> arguments, Func<Stream, CancellationToken, Task> readOutput,
        Action<string>? errorLine, CancellationToken ct)
    {
        var info = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);

        using var process = Process.Start(info) ?? throw new IOException("Não foi possível iniciar o ffmpeg.");
        var errors = new List<string>();
        try
        {
            var stderr = Task.Run(async () =>
            {
                while (await process.StandardError.ReadLineAsync(ct).ConfigureAwait(false) is { } line)
                {
                    lock (errors) errors.Add(line);
                    errorLine?.Invoke(line);
                }
            }, ct);
            await readOutput(process.StandardOutput.BaseStream, ct).ConfigureAwait(false);
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
            await stderr.ConfigureAwait(false);
        }
        catch (Exception)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            throw;
        }

        lock (errors) return new FfmpegResult(process.ExitCode, [.. errors.Where(l => l.Trim().Length > 0)]);
    }

    /// <summary>
    /// Faixas de áudio da listagem que o ffmpeg escreve ao abrir o arquivo, na ordem de "0:a:N":
    /// "Stream #0:1[0x2](eng): Audio: aac (LC), 48000 Hz, 5.1, fltp (default)".
    /// </summary>
    public static IReadOnlyList<FfmpegAudioTrack> ParseAudioTracks(IEnumerable<string> lines)
    {
        var tracks = new List<FfmpegAudioTrack>();
        foreach (var line in lines)
        {
            var match = AudioTrackRegex().Match(line);
            if (!match.Success) continue;

            // O layout vem logo depois da taxa de amostragem: "48000 Hz, 5.1(side), fltp".
            var parts = match.Groups["details"].Value.Split(", ");
            var hz = Array.FindIndex(parts, p => p.EndsWith(" Hz", StringComparison.Ordinal));
            var layout = hz >= 0 && hz + 1 < parts.Length ? parts[hz + 1].Trim() : null;
            var language = match.Groups["language"].Success ? match.Groups["language"].Value : null;
            tracks.Add(new FfmpegAudioTrack(tracks.Count, language, layout, line.Contains("(default)", StringComparison.Ordinal)));
        }
        return tracks;
    }

    /// <summary>"  Duration: 00:47:12.34, start: ..." → 47 min 12,34 s.</summary>
    public static TimeSpan? ParseDuration(string line)
    {
        var trimmed = line.TrimStart();
        if (!trimmed.StartsWith("Duration:", StringComparison.Ordinal)) return null;
        var value = trimmed["Duration:".Length..].Split(',')[0].Trim();
        return TimeSpan.TryParseExact(value, @"hh\:mm\:ss\.FF", CultureInfo.InvariantCulture, out var duration) ? duration : null;
    }

    [GeneratedRegex(@"^\s*Stream #0:\d+(?:\[[^\]]*\])?(?:\((?<language>[^)]*)\))?: Audio: (?<details>.*)$")]
    private static partial Regex AudioTrackRegex();
}

/// <summary>Procura o ffmpeg: caminho configurado (arquivo ou pasta) e depois o PATH e locais comuns.</summary>
public static class FfmpegLocator
{
    public static string ExecutableName => OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";

    public static string? Find(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var path = configured.Trim().Trim('"');
            if (File.Exists(path)) return path;
            if (Directory.Exists(path) && File.Exists(Path.Combine(path, ExecutableName))) return Path.Combine(path, ExecutableName);
            return null;
        }

        return Candidates().FirstOrDefault(File.Exists);
    }

    private static IEnumerable<string> Candidates()
    {
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            yield return Path.Combine(dir.Trim('"'), ExecutableName);

        if (OperatingSystem.IsWindows())
        {
            yield return @"C:\ffmpeg\bin\ffmpeg.exe";
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (programFiles.Length > 0) yield return Path.Combine(programFiles, "ffmpeg", "bin", ExecutableName);
        }
        else
        {
            yield return "/opt/homebrew/bin/ffmpeg";
            yield return "/usr/local/bin/ffmpeg";
            yield return "/usr/bin/ffmpeg";
            yield return "/snap/bin/ffmpeg";
        }
    }
}
