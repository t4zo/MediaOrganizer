using System.Collections.Concurrent;
using System.IO.Hashing;
using System.Text;

namespace MediaOrganizer.Core.Metadata;

/// <summary>
/// Cache das respostas do TMDb em memória e em disco (<c>data/cache</c>),
/// para reanálises rápidas e para respeitar o limite de requisições da API.
/// </summary>
public sealed class MetadataCache(string directory, TimeSpan timeToLive)
{
    private readonly ConcurrentDictionary<string, string> _memory = new();

    public static TimeSpan DefaultTimeToLive { get; } = TimeSpan.FromDays(7);

    /// <param name="key">Caminho + query da requisição, sem a chave da API.</param>
    /// <param name="allowExpired">Aceita respostas vencidas (sem conexão, um título antigo vale mais que nenhum).</param>
    public string? Get(string key, bool allowExpired = false)
    {
        if (_memory.TryGetValue(key, out var cached)) return cached;

        var file = FileFor(key);
        if (!File.Exists(file)) return null;
        var expired = DateTime.UtcNow - File.GetLastWriteTimeUtc(file) > timeToLive;
        if (expired && !allowExpired) return null;

        try
        {
            var json = File.ReadAllText(file);
            // Uma resposta vencida não entra na memória: com a conexão de volta, ela precisa ser buscada de novo.
            if (!expired) _memory[key] = json;
            return json;
        }
        catch (IOException)
        {
            return null;
        }
    }

    public void Set(string key, string json)
    {
        _memory[key] = json;
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(FileFor(key), json);
        }
        catch (IOException)
        {
            // Falha de cache em disco não deve interromper a análise.
        }
    }

    public void Clear()
    {
        _memory.Clear();
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }

    private string FileFor(string key) => Path.Combine(directory, HashOf(key) + ".json");

    /// <summary>Nome de arquivo para uma chave de cache.</summary>
    internal static string HashOf(string key) => Convert.ToHexStringLower(XxHash128.Hash(Encoding.UTF8.GetBytes(key)));
}
