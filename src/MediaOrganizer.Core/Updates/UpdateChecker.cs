using MediaOrganizer.Core.State;

namespace MediaOrganizer.Core.Updates;

/// <summary>Sabe se há versão nova, consultando o GitHub no máximo uma vez por dia.</summary>
public sealed class UpdateChecker(GitHubReleases releases, string stateFile, TimeProvider time, Version current, bool isPreRelease)
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    private readonly Version _current = AppVersion.ThreeParts(current);
    private UpdateState _state = JsonStore.Load(stateFile, CoreJsonContext.Default.UpdateState, () => new UpdateState());

    /// <summary>A versão nova conhecida, ou <c>null</c> se a atual é a mais nova (ou nada foi consultado).</summary>
    public Version? Available => GitHubReleases.VersionOf(_state.Latest) is { } latest && IsNewer(latest) ? latest : null;

    /// <summary>A versão mais nova com os arquivos dela, depois de uma consulta que deu certo nesta execução.</summary>
    public Release? Latest { get; private set; }

    /// <summary>Quem usa um pré-lançamento, como a 1.6.0-rc.1, ainda não tem a versão final de mesmo número.</summary>
    private bool IsNewer(Version latest) => latest > _current || isPreRelease && latest == _current;

    /// <summary>Consulta agora.</summary>
    /// <returns><c>false</c> se não deu para saber; o que já se sabia continua valendo.</returns>
    public async Task<bool> CheckAsync(CancellationToken ct = default)
    {
        if (await releases.LatestAsync(ct).ConfigureAwait(false) is not { } release) return false;

        Latest = release;
        _state = new UpdateState { CheckedAt = time.GetUtcNow(), Latest = release.Version.ToString() };
        try
        {
            JsonStore.Save(stateFile, _state, CoreJsonContext.Default.UpdateState);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Sem gravar, a consulta se repete na próxima abertura.
        }
        return true;
    }

    /// <summary>Consulta só se a última que deu certo tem mais de 24 horas, ou uma data no futuro (relógio corrigido).</summary>
    public Task CheckIfDueAsync(CancellationToken ct = default) =>
        _state.CheckedAt is { } last && time.GetUtcNow() - last is var age && age >= TimeSpan.Zero && age < Interval ? Task.CompletedTask : CheckAsync(ct);
}
