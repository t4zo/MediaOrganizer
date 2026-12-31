using Avalonia.Media.Imaging;
using MediaOrganizer.Core.Metadata;

namespace MediaOrganizer.App.Services;

/// <summary>Imagens do TMDb para as telas: da memória, do disco ou da rede, nessa ordem.</summary>
public sealed class ImageLoader(HttpClient http, ImageCache disk, long memoryLimit = 100L * 1024 * 1024)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, LinkedListNode<Entry>> _memory = [];
    private readonly LinkedList<Entry> _byUse = []; // a usada por último fica na frente
    private readonly Dictionary<string, Task<Bitmap?>> _loading = [];
    private long _bytes;

    private sealed record Entry(string Key, Bitmap Image)
    {
        public long Bytes => 4L * Image.PixelSize.Width * Image.PixelSize.Height;
    }

    /// <summary>A imagem, só se já estiver na memória.</summary>
    public Bitmap? Peek(string? path, TmdbImageSize size)
    {
        if (path is null) return null;
        lock (_lock) return Find(TmdbImages.Key(path, size));
    }

    /// <returns>A imagem, ou <c>null</c> em qualquer falha: ela é decorativa, e a próxima chamada tenta de novo.</returns>
    public Task<Bitmap?> LoadAsync(string? path, TmdbImageSize size)
    {
        if (path is null) return Task.FromResult<Bitmap?>(null);
        var key = TmdbImages.Key(path, size);
        lock (_lock)
        {
            if (Find(key) is { } image) return Task.FromResult<Bitmap?>(image);
            if (!_loading.TryGetValue(key, out var loading))
                _loading[key] = loading = Task.Run(() => FetchAsync(key, TmdbImages.Url(path, size)));
            return loading;
        }
    }

    private Bitmap? Find(string key)
    {
        if (!_memory.TryGetValue(key, out var node)) return null;
        _byUse.Remove(node);
        _byUse.AddFirst(node);
        return node.Value.Image;
    }

    private async Task<Bitmap?> FetchAsync(string key, string url)
    {
        var image = FromDisk(key) ?? await DownloadAsync(key, url).ConfigureAwait(false);
        lock (_lock)
        {
            _loading.Remove(key);
            if (image is not null) Keep(new Entry(key, image));
        }
        return image;
    }

    private void Keep(Entry entry)
    {
        _memory[entry.Key] = _byUse.AddFirst(entry);
        _bytes += entry.Bytes;
        while (_bytes > memoryLimit && _byUse.Last is { } oldest && oldest != _byUse.First)
        {
            // Sem Dispose: a imagem ainda pode estar na tela. A memória volta quando ninguém mais a usar.
            _byUse.RemoveLast();
            _memory.Remove(oldest.Value.Key);
            _bytes -= oldest.Value.Bytes;
        }
    }

    private Bitmap? FromDisk(string key)
    {
        if (disk.Get(key) is not { } content) return null;
        if (Decode(content) is { } image) return image;
        disk.Remove(key); // arquivo danificado
        return null;
    }

    private async Task<Bitmap?> DownloadAsync(string key, string url)
    {
        try
        {
            var content = await http.GetByteArrayAsync(new Uri(url)).ConfigureAwait(false);
            var image = Decode(content);
            if (image is not null) disk.Set(key, content);
            return image;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static Bitmap? Decode(byte[] content)
    {
        try
        {
            using var stream = new MemoryStream(content);
            return new Bitmap(stream);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
