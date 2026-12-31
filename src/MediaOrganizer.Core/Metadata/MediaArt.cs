namespace MediaOrganizer.Core.Metadata;

/// <summary>Caminhos das imagens de uma obra no TMDb ("/abc.jpg").</summary>
public sealed record MediaArt(string? PosterPath, string? BackdropPath);

public enum TmdbImageSize { W154, W342, W1280 }

public static class TmdbImages
{
    public static string Url(string path, TmdbImageSize size) => "https://image.tmdb.org/t/p/" + Key(path, size);

    /// <summary>Tamanho e caminho ("w342/abc.jpg"): identifica a imagem nos caches.</summary>
    public static string Key(string path, TmdbImageSize size)
    {
        var folder = size switch
        {
            TmdbImageSize.W154 => "w154",
            TmdbImageSize.W342 => "w342",
            _ => "w1280",
        };
        return folder + path;
    }
}
