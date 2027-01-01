namespace MediaOrganizer.Core.State;

/// <summary>Mantém as configurações em memória e as persiste em <c>data/settings.json</c>.</summary>
public sealed class SettingsStore(DataPaths paths)
{
    private readonly Lock _lock = new();
    private bool _pending;

    public AppSettings Current { get; private set; } = JsonStore.Load(paths.SettingsFile, CoreJsonContext.Default.AppSettings, () => new AppSettings());

    /// <summary>
    /// Não deu para gravar (disco cheio, pasta só de leitura). A mudança vale enquanto o app estiver aberto e vai junto
    /// na próxima gravação que der certo. Pode vir de qualquer thread.
    /// </summary>
    public event Action<Exception>? SaveFailed;

    /// <returns><c>false</c> se a mudança não pôde ser gravada (veja <see cref="SaveFailed"/>).</returns>
    public bool Update(Action<AppSettings> change)
    {
        Exception failure;
        lock (_lock)
        {
            change(Current);
            try
            {
                JsonStore.Save(paths.SettingsFile, Current, CoreJsonContext.Default.AppSettings);
                _pending = false;
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _pending = true;
                failure = e;
            }
        }
        SaveFailed?.Invoke(failure);
        return false;
    }

    /// <summary>Tenta de novo, se a última gravação falhou.</summary>
    public void SavePending()
    {
        lock (_lock)
        {
            if (!_pending) return;
        }
        Update(_ => { });
    }

    public int? GetMatch(string matchKey)
    {
        lock (_lock)
        {
            return Current.Matches.TryGetValue(matchKey, out var id) ? id : null;
        }
    }

    public void SetMatch(string matchKey, int tmdbId) => Update(s => s.Matches[matchKey] = tmdbId);
}
