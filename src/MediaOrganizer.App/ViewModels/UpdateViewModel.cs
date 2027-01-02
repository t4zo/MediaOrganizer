using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.App.Services;
using MediaOrganizer.Core;
using MediaOrganizer.Core.State;
using MediaOrganizer.Core.Updates;

namespace MediaOrganizer.App.ViewModels;

/// <summary>A versão do app e a mais nova: o aviso no menu e o grupo "Sobre" de Configurações.</summary>
public sealed partial class UpdateViewModel(UpdateChecker checker, IUpdateInstaller installer, SettingsStore settings, ShellServices shell) : ObservableObject
{
    private const string AlreadyNewest = "Você já tem a versão mais nova.";

    public string AppText { get; } = $"MediaOrganizer {AppVersion.Text}";

    public bool HasNewVersion => checker.Available is not null;

    public string NewVersionText => $"Versão {checker.Available}";

    /// <summary>O aviso no menu. Uma busca manual mostra o resultado em Configurações mesmo com ele desligado.</summary>
    public bool ShowsNotice => HasNewVersion && (IsAutomatic || CanRestart);

    public string NoticeText => CanRestart ? "Reinicie para usar" : "Já disponível";

    /// <summary>Consultar ao abrir e avisar. Ligar vale a partir da próxima abertura.</summary>
    public bool IsAutomatic
    {
        get => settings.Current.CheckForUpdates;
        set
        {
            if (value == IsAutomatic) return;
            settings.Update(s => s.CheckForUpdates = value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowsNotice));
        }
    }

    [ObservableProperty]
    public partial bool IsUpdating { get; private set; }

    /// <summary>Até a versão nova abrir; depois ela já está esperando esta fechar.</summary>
    [ObservableProperty]
    public partial bool CanCancel { get; private set; }

    /// <summary>A versão nova está pronta e espera a pessoa mandar reiniciar.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsNotice), nameof(NoticeText))]
    public partial bool CanRestart { get; private set; }

    /// <summary>A pessoa mandou reiniciar, mesmo com coisas por aplicar. Um para cada atualização.</summary>
    private TaskCompletionSource _restart = new();

    /// <summary>Embaixo do nome do app: a versão disponível, o andamento ou o que deu errado.</summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <summary>A tela Configurações deve rolar até o grupo "Sobre".</summary>
    [ObservableProperty]
    public partial bool AboutRequested { get; set; }

    /// <summary>Ao abrir a janela: conta como foi a atualização, se houve uma, e vê se há versão nova.</summary>
    /// <param name="args">Os argumentos do programa.</param>
    public async Task StartAsync(IReadOnlyList<string> args)
    {
        if (args.Contains(UpdateHandover.DoneArgument))
        {
            shell.ShowToast($"MediaOrganizer atualizado para a versão {AppVersion.Text}.");
            await Task.Run(installer.CleanUp); // pode esperar quem trocou fechar
        }
        else if (args.Contains(UpdateHandover.FailedArgument))
        {
            shell.ShowToast("Não foi possível trocar o programa. Baixe a versão nova pela página.", isError: true);
            await OpenNotesAsync();
            await Task.Run(installer.CleanUp);
        }

        if (!IsAutomatic) return;
        await checker.CheckIfDueAsync();
        if (!IsUpdating) ShowResult();
    }

    [RelayCommand]
    private async Task CheckAsync()
    {
        var known = await checker.CheckAsync();
        if (!IsUpdating) ShowResult(known ? AlreadyNewest : "Não foi possível consultar o GitHub. Tente de novo mais tarde.");
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task UpdateAsync(CancellationToken ct)
    {
        if (!installer.IsAvailable)
        {
            await OpenNotesAsync();
            return;
        }

        (IsUpdating, CanCancel) = (true, true);
        string? problem = null;
        try
        {
            // De novo: os endereços dos arquivos não ficam guardados, e a versão pode ter sido retirada.
            if (!await checker.CheckAsync(ct)) throw new UpdateException(UpdateFailure.Interrupted);
            NotifyVersion();
            if (checker is { Available: not null, Latest: { } release }) await InstallAsync(release, ct);
            else problem = AlreadyNewest;
        }
        catch (OperationCanceledException)
        {
            // Volta a oferecer a versão.
        }
        catch (UpdateException e)
        {
            problem = await ExplainAsync(e.Failure);
        }
        finally
        {
            (IsUpdating, CanCancel) = (false, false);
        }
        ShowResult();
        if (problem is not null) Status = problem;
    }

    private async Task InstallAsync(Release release, CancellationToken ct)
    {
        _restart = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var program = await DownloadAsync(release, ct);
        try
        {
            await WaitToCloseAsync(release, ct);
            Status = $"Abrindo a versão {release.Version}…";
            await installer.StartAsync(program, ct);
        }
        catch
        {
            await Task.Run(installer.CleanUp, CancellationToken.None);
            throw;
        }

        CanCancel = false;
        await WaitToCloseAsync(release, CancellationToken.None);
        shell.CloseWindow(); // sem nenhum await depois da última conferência: nada pode ter começado
    }

    private async Task<string> DownloadAsync(Release release, CancellationToken ct)
    {
        var downloading = true;
        void Show(double done)
        {
            if (downloading) Status = $"Baixando a versão {release.Version}: {Math.Floor(done * 100):0}%";
        }

        Show(0);
        try
        {
            return await installer.DownloadAsync(release, new Progress<double>(Show), ct);
        }
        finally
        {
            downloading = false; // os últimos avisos ainda podem estar na fila
        }
    }

    /// <summary>Espera o trabalho em arquivos terminar e, se a pessoa perderia algo, ela mandar reiniciar.</summary>
    private async Task WaitToCloseAsync(Release release, CancellationToken ct)
    {
        while (true)
        {
            if (shell.IsWorking)
            {
                Status = $"A versão {release.Version} está pronta. O app reinicia quando terminar o que está fazendo.";
                await shell.WhenIdleAsync(ct);
            }
            else if (shell.HasUnapplied && !_restart.Task.IsCompleted) await AskToRestartAsync(release, ct);
            else return;
        }
    }

    private async Task AskToRestartAsync(Release release, CancellationToken ct)
    {
        Status = $"A versão {release.Version} está pronta. Reiniciar agora descarta o que você ainda não aplicou.";
        CanRestart = true;
        shell.ShowToast(Status, actionText: "Reiniciar agora", action: () =>
        {
            Restart();
            return Task.CompletedTask;
        });
        try
        {
            await _restart.Task.WaitAsync(ct);
        }
        finally
        {
            CanRestart = false;
        }
    }

    [RelayCommand]
    private void Restart() => _restart.TrySetResult();

    /// <returns>O que dizer, ou <c>null</c> para continuar oferecendo a versão.</returns>
    private async Task<string?> ExplainAsync(UpdateFailure failure)
    {
        if (failure is UpdateFailure.Unavailable or UpdateFailure.Mismatch or UpdateFailure.DidNotOpen) await OpenNotesAsync();
        return failure switch
        {
            UpdateFailure.Interrupted => "O download foi interrompido. Tente de novo.",
            UpdateFailure.Mismatch => "O arquivo baixado não confere com o publicado. Baixe pela página.",
            UpdateFailure.DidNotOpen => "O sistema não deixou abrir a versão nova. Baixe pela página.",
            UpdateFailure.AnotherWindow => "Feche a outra janela do MediaOrganizer e tente de novo.",
            _ => null,
        };
    }

    [RelayCommand]
    private Task OpenNotesAsync() => shell.OpenUrlAsync(GitHubReleases.Page);

    /// <summary>O aviso do menu leva ao botão de atualizar.</summary>
    [RelayCommand]
    private void Show()
    {
        AboutRequested = true;
        shell.Navigate(Page.Settings);
    }

    /// <param name="otherwise">O que dizer quando não há versão nova.</param>
    private void ShowResult(string? otherwise = null)
    {
        NotifyVersion();
        Status = checker.Available is not { } version ? otherwise
            : installer.IsAvailable ? $"A versão {version} está disponível. Ao atualizar, o app fecha e abre de novo."
            : $"A versão {version} está disponível. Atualizar abre a página para baixar.";
    }

    private void NotifyVersion()
    {
        OnPropertyChanged(nameof(HasNewVersion));
        OnPropertyChanged(nameof(NewVersionText));
        OnPropertyChanged(nameof(ShowsNotice));
    }
}
