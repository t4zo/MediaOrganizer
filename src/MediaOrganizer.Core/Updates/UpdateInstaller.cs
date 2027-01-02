namespace MediaOrganizer.Core.Updates;

public interface IUpdateInstaller
{
    /// <summary>Este app consegue se trocar sozinho, onde está?</summary>
    bool IsAvailable { get; }

    /// <returns>O programa novo, para <see cref="StartAsync"/>.</returns>
    /// <exception cref="UpdateException" />
    Task<string> DownloadAsync(Release release, IProgress<double> progress, CancellationToken ct);

    /// <summary>Abre a versão nova, que espera esta fechar. Depois disto, o app precisa fechar.</summary>
    /// <exception cref="UpdateException" />
    Task StartAsync(string program, CancellationToken ct);

    void CleanUp();
}

/// <summary>Baixa e troca o app em execução. Com <paramref name="app"/> nulo, ele não sabe se trocar.</summary>
public sealed class UpdateInstaller(UpdateDownloader downloader, InstalledApp? app, string directory) : IUpdateInstaller
{
    private InstalledApp App => app ?? throw new UpdateException(UpdateFailure.Unavailable);

    public bool IsAvailable => app?.CanBeReplaced() == true;

    public Task<string> DownloadAsync(Release release, IProgress<double> progress, CancellationToken ct) => downloader.DownloadAsync(release, App, progress, ct);

    public Task StartAsync(string program, CancellationToken ct) =>
        UpdateHandover.StartAsync(program, App, Path.Combine(directory, "pronto"), Environment.ProcessId, ct);

    public void CleanUp()
    {
        if (app is not null) UpdateHandover.CleanUp(app, directory);
    }
}
