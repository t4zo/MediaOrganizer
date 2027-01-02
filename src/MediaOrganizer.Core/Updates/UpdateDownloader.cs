using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace MediaOrganizer.Core.Updates;

/// <summary>Baixa a versão nova, confere e deixa pronta para abrir.</summary>
public sealed class UpdateDownloader(HttpClient http, string directory)
{
    private const string TrustedPath = "/t4zo/MediaOrganizer/releases/download/";

    /// <summary>Sem receber nada por este tempo, a conexão é dada como perdida.</summary>
    internal TimeSpan StallTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <returns>O programa novo, pronto para abrir: o executável ou o <c>.app</c>.</returns>
    /// <exception cref="UpdateException">Nada do que foi baixado fica no disco.</exception>
    public async Task<string> DownloadAsync(Release release, InstalledApp app, IProgress<double>? progress, CancellationToken ct = default)
    {
        var asset = release.Assets.FirstOrDefault(a => a.Name == app.AssetName);
        if (asset?.Sha256 is null || !IsTrusted(asset.Url)) throw new UpdateException(UpdateFailure.Unavailable);

        try
        {
            Clear();
            Directory.CreateDirectory(directory);
            var part = Path.Combine(directory, "pacote.part");
            await ReceiveAsync(asset, part, progress, ct).ConfigureAwait(false);
            var program = await UnpackAsync(part, app.Kind, ct).ConfigureAwait(false);
            File.Delete(part);
            return program;
        }
        catch (Exception e)
        {
            TryClear();
            if (e is UpdateException || e is OperationCanceledException && ct.IsCancellationRequested) throw;
            if (e is InvalidDataException) throw new UpdateException(UpdateFailure.Mismatch, e);
            if (e is HttpRequestException or IOException or UnauthorizedAccessException or OperationCanceledException) throw new UpdateException(UpdateFailure.Interrupted, e);
            throw;
        }
    }

    private static bool IsTrusted(Uri url) =>
        url is { Scheme: "https", Host: "github.com", IsDefaultPort: true } && url.AbsolutePath.StartsWith(TrustedPath, StringComparison.Ordinal);

    private async Task ReceiveAsync(ReleaseAsset asset, string part, IProgress<double>? progress, CancellationToken ct)
    {
        using var stalled = CancellationTokenSource.CreateLinkedTokenSource(ct);
        stalled.CancelAfter(StallTimeout);
        using var request = new HttpRequestMessage(HttpMethod.Get, asset.Url);
        request.Headers.UserAgent.ParseAdd($"MediaOrganizer/{AppVersion.Text}");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stalled.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var body = await response.Content.ReadAsStreamAsync(stalled.Token).ConfigureAwait(false);
        await using var _ = body.ConfigureAwait(false);
        var file = File.Create(part);
        await using var __ = file.ConfigureAwait(false);

        var buffer = new byte[128 * 1024];
        long received = 0;
        int count;
        while ((count = await body.ReadAsync(buffer, stalled.Token).ConfigureAwait(false)) > 0)
        {
            stalled.CancelAfter(StallTimeout);
            received += count;
            if (received > asset.Size) throw new UpdateException(UpdateFailure.Mismatch);
            hash.AppendData(buffer, 0, count);
            await file.WriteAsync(buffer.AsMemory(0, count), ct).ConfigureAwait(false);
            progress?.Report((double)received / asset.Size);
        }

        if (received != asset.Size || Convert.ToHexStringLower(hash.GetHashAndReset()) != asset.Sha256) throw new UpdateException(UpdateFailure.Mismatch);
    }

    private async Task<string> UnpackAsync(string part, PackageKind kind, CancellationToken ct)
    {
        switch (kind)
        {
            case PackageKind.WindowsExe:
                var exe = Path.Combine(directory, "MediaOrganizer.exe");
                await Task.Run(() => UpdateHandover.Retry(() => File.Move(part, exe)), ct).ConfigureAwait(false);
                return exe;
            case PackageKind.LinuxTarGz:
                return await UnpackTarAsync(part, Path.Combine(directory, "MediaOrganizer"), ct).ConfigureAwait(false);
            default:
                // O ditto preserva as permissões e a assinatura do pacote.
                var folder = Path.Combine(directory, "pacote");
                using (var ditto = Process.Start("/usr/bin/ditto", ["-x", "-k", part, folder]))
                {
                    await ditto.WaitForExitAsync(ct).ConfigureAwait(false);
                    if (ditto.ExitCode != 0) throw new InvalidDataException("O pacote não pôde ser aberto.");
                }
                return Directory.GetDirectories(folder, "*.app").FirstOrDefault() ?? throw new InvalidDataException("O pacote não traz o app.");
        }
    }

    /// <summary>Só o programa interessa, e vai para um caminho escolhido aqui, não pelo pacote.</summary>
    private static async Task<string> UnpackTarAsync(string part, string program, CancellationToken ct)
    {
        using var gzip = new GZipStream(File.OpenRead(part), CompressionMode.Decompress);
        using var tar = new TarReader(gzip);
        while (await tar.GetNextEntryAsync(cancellationToken: ct).ConfigureAwait(false) is { } entry)
        {
            if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile) || Path.GetFileName(entry.Name) != "MediaOrganizer") continue;
            await entry.ExtractToFileAsync(program, overwrite: true, ct).ConfigureAwait(false);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(program, File.GetUnixFileMode(program) | UnixFileMode.UserRead | UnixFileMode.UserExecute);
            return program;
        }
        throw new InvalidDataException("O pacote não traz o programa.");
    }

    private void Clear()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }

    private void TryClear()
    {
        try
        {
            Clear();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A próxima tentativa limpa.
        }
    }
}
