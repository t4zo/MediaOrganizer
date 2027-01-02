using MediaOrganizer.Core.Updates;

namespace MediaOrganizer.App.Tests.Support;

/// <summary>No lugar de quem baixa e troca o programa: nada sai da memória.</summary>
internal sealed class FakeInstaller : IUpdateInstaller
{
    public bool IsAvailable { get; set; } = true;

    /// <summary>Segura o download até ser completado.</summary>
    public TaskCompletionSource? Hold { get; set; }

    /// <summary>Segura a abertura da versão nova até ser completado.</summary>
    public TaskCompletionSource? HoldStart { get; set; }

    public UpdateFailure? DownloadFailure { get; set; }
    public UpdateFailure? StartFailure { get; set; }
    public Version? Downloaded { get; private set; }
    public bool Starting { get; private set; }
    public bool Started { get; private set; }
    public bool CleanedUp { get; private set; }
    public IProgress<double>? Progress { get; private set; }

    public async Task<string> DownloadAsync(Release release, IProgress<double> progress, CancellationToken ct)
    {
        (Progress, Downloaded) = (progress, release.Version);
        if (Hold is { } hold) await hold.Task.WaitAsync(ct);
        return DownloadFailure is { } failure ? throw new UpdateException(failure) : "programa novo";
    }

    public async Task StartAsync(string program, CancellationToken ct)
    {
        Starting = true;
        if (HoldStart is { } hold) await hold.Task.WaitAsync(ct);
        if (StartFailure is { } failure) throw new UpdateException(failure);
        Started = program == "programa novo";
    }

    public void CleanUp() => CleanedUp = true;
}
