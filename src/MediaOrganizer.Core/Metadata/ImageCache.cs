using System.IO.Hashing;

namespace MediaOrganizer.Core.Metadata;

/// <summary>
/// Imagens do TMDb em disco, para aparecerem na hora e sem internet. Passando do limite, saem as usadas há mais tempo
/// (a data de modificação do arquivo é a do último uso). Cada arquivo começa com o hash da imagem: cortada por uma
/// queda de energia, ela ainda abriria, com uma parte preta.
/// </summary>
public sealed class ImageCache(string directory, long maxBytes, TimeProvider? time = null)
{
    public const long DefaultMaxBytes = 200L * 1024 * 1024;
    private const int HashBytes = 16;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Lock _lock = new();
    private long? _total;

    public byte[]? Get(string key)
    {
        var file = FileFor(key);
        try
        {
            if (!File.Exists(file)) return null;
            var saved = File.ReadAllBytes(file);
            if (Checked(saved) is { } content)
            {
                try
                {
                    Touch(file);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // Sem poder mudar a data, a imagem ainda serve: só fica fora da ordem de uso.
                }
                return content;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        Remove(key); // arquivo danificado
        return null;
    }

    /// <summary>A imagem, se for a mesma que foi gravada.</summary>
    private static byte[]? Checked(byte[] saved) =>
        saved.Length > HashBytes && XxHash128.Hash(saved.AsSpan(HashBytes)).AsSpan().SequenceEqual(saved.AsSpan(0, HashBytes)) ? saved[HashBytes..] : null;

    public void Set(string key, byte[] content)
    {
        var file = FileFor(key);
        var temporary = $"{file}.{Guid.NewGuid():N}.tmp"; // o arquivo só ganha o nome final inteiro
        try
        {
            lock (_lock)
            {
                Directory.CreateDirectory(directory);
                _total ??= Files().Sum(f => f.Length);
                var replaced = new FileInfo(file) is { Exists: true } old ? old.Length : 0;
                File.WriteAllBytes(temporary, [.. XxHash128.Hash(content), .. content]);
                Touch(temporary);
                File.Move(temporary, file, overwrite: true);
                _total += HashBytes + content.Length - replaced;
                if (_total > maxBytes) Trim();
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Sem cache em disco a imagem ainda aparece, só precisa ser baixada de novo.
            TryDelete(temporary);
        }
    }

    private void Remove(string key)
    {
        lock (_lock)
        {
            TryDelete(FileFor(key));
            _total = null;
        }
    }

    /// <summary>Reconta a pasta (outra janela do app ou a limpeza do cache podem ter mexido nela) e apaga o excesso.</summary>
    private void Trim()
    {
        var files = Files().OrderBy(f => f.LastWriteTimeUtc).ToList();
        var total = files.Sum(f => f.Length);
        foreach (var file in files.TakeWhile(_ => total > maxBytes))
        {
            if (TryDelete(file.FullName)) total -= file.Length;
        }
        _total = total;
    }

    private List<FileInfo> Files()
    {
        var files = new List<FileInfo>();
        foreach (var file in new DirectoryInfo(directory).EnumerateFiles())
        {
            try
            {
                _ = file.Length;
                files.Add(file);
            }
            catch (FileNotFoundException)
            {
                // Apagado por outra instância durante a contagem.
            }
        }
        return files;
    }

    private void Touch(string file) => File.SetLastWriteTimeUtc(file, _time.GetUtcNow().UtcDateTime);

    private static bool TryDelete(string file)
    {
        try
        {
            File.Delete(file);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private string FileFor(string key) => Path.Combine(directory, MetadataCache.HashOf(key));
}
