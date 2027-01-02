using System.Net.Http.Headers;
using System.Text.Json;
using MediaOrganizer.Core.Subtitles;

namespace MediaOrganizer.Core.Updates;

/// <param name="Sha256">Em minúsculas, sem o prefixo "sha256:"; null se o GitHub não informou.</param>
public sealed record ReleaseAsset(string Name, Uri Url, long Size, string? Sha256);

public sealed record Release(Version Version, IReadOnlyList<ReleaseAsset> Assets);

/// <summary>As versões publicadas do app.</summary>
public sealed class GitHubReleases(HttpClient http)
{
    /// <summary>Ignora pré-lançamentos.</summary>
    public const string LatestReleaseApi = "https://api.github.com/repos/t4zo/MediaOrganizer/releases/latest";
    public const string Page = "https://github.com/t4zo/MediaOrganizer/releases/latest";

    /// <returns>A versão mais nova publicada, ou <c>null</c> se não deu para saber.</returns>
    public async Task<Release?> LatestAsync(CancellationToken ct = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApi);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            request.Headers.UserAgent.ParseAdd($"MediaOrganizer/{AppVersion.Text}");
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;

            using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));
            return VersionOf(json.RootElement.Str("tag_name")) is { } version
                ? new Release(version, [.. json.RootElement.Items("assets").Select(Asset).OfType<ReleaseAsset>()])
                : null;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>"v1.6.0" ou "1.6.0": sempre três números.</summary>
    internal static Version? VersionOf(string? tag) =>
        Version.TryParse(tag?.TrimStart('v'), out var version) && version is { Build: >= 0, Revision: -1 } ? version : null;

    private static ReleaseAsset? Asset(JsonElement asset)
    {
        if (asset.Str("name") is not { } name || asset.Long("size") is not { } size ||
            !Uri.TryCreate(asset.Str("browser_download_url"), UriKind.Absolute, out var url)) return null;

        const string prefix = "sha256:";
        var digest = asset.Str("digest");
        var sha256 = digest?.StartsWith(prefix, StringComparison.Ordinal) == true ? digest[prefix.Length..].ToLowerInvariant() : null;
        return new ReleaseAsset(name, url, size, sha256);
    }
}
