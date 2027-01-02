using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaOrganizer.App.ViewModels;

namespace MediaOrganizer.App.Services;

public enum Page
{
    Organize,
    Collection,
    Subtitles,
    History,
    Settings,
}

/// <summary>
/// Serviços de "casca" usados pelos ViewModels: diálogos sobrepostos, notificações (toast),
/// seletor de pastas, abrir links/pastas e navegação. Mantém os ViewModels sem dependência de janelas.
/// </summary>
public sealed partial class ShellServices : ObservableObject
{
    private static readonly TimeSpan ToastDuration = TimeSpan.FromSeconds(8);

    /// <summary>Janela principal (definida pelo App ao iniciar).</summary>
    public TopLevel? Host { get; set; }

    /// <summary>Diálogo exibido sobre o conteúdo (null = nenhum).</summary>
    [ObservableProperty]
    public partial IDialog? Dialog { get; private set; }

    [ObservableProperty]
    public partial ToastViewModel? Toast { get; private set; }

    private int _work;
    private TaskCompletionSource _idle = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Há arquivos da pessoa sendo mexidos: o app não pode fechar para se atualizar.</summary>
    public bool IsWorking => _work > 0;

    /// <summary>Marca um trecho que mexe em arquivos, até o <c>Dispose</c>. Só na thread da interface.</summary>
    public IDisposable BeginWork()
    {
        if (_work++ == 0)
        {
            _idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            OnPropertyChanged(nameof(IsWorking));
        }
        return new Work(this);
    }

    public Task WhenIdleAsync(CancellationToken ct) => IsWorking ? _idle.Task.WaitAsync(ct) : Task.CompletedTask;

    private void EndWork()
    {
        if (--_work > 0) return;
        OnPropertyChanged(nameof(IsWorking));
        _idle.TrySetResult();
    }

    private sealed class Work(ShellServices shell) : IDisposable
    {
        private bool _ended;

        public void Dispose()
        {
            if (_ended) return;
            _ended = true;
            shell.EndWork();
        }
    }

    private readonly List<Func<bool>> _unapplied = [];

    /// <summary>Cada tela com escolhas que só valem depois de aplicadas diz aqui se há alguma.</summary>
    public void WatchUnapplied(Func<bool> hasUnapplied) => _unapplied.Add(hasUnapplied);

    /// <summary>Fechar agora jogaria fora um diálogo aberto ou o que a pessoa ainda não aplicou.</summary>
    public bool HasUnapplied => Dialog is not null || _unapplied.Any(has => has());

    public void CloseWindow() => (Host as Window)?.Close();

    /// <summary>Quem abre um endereço no navegador; <c>null</c> usa o sistema.</summary>
    public Func<Uri, Task>? UrlOpener { get; set; }

    public event Action<Page>? NavigationRequested;

    public void Navigate(Page page) => NavigationRequested?.Invoke(page);

    public async Task<TResult?> ShowDialogAsync<TResult>(DialogViewModel<TResult> dialog)
    {
        Dialog = dialog;
        try
        {
            return await dialog.Completion;
        }
        finally
        {
            Dialog = null;
        }
    }

    public Task<bool> ConfirmAsync(string title, string message, string confirmText, bool destructive = false) =>
        ShowDialogAsync(new ConfirmDialogViewModel(title, message, confirmText, destructive));

    public void ShowToast(string message, bool isError = false, string? actionText = null, Func<Task>? action = null)
    {
        var toast = new ToastViewModel(message, isError, actionText, action, t => { if (Toast == t) Toast = null; });
        Toast = toast;
        _ = DismissLaterAsync(toast);
    }

    private async Task DismissLaterAsync(ToastViewModel toast)
    {
        await Task.Delay(isErrorDuration(toast));
        if (Toast == toast) Toast = null;

        static TimeSpan isErrorDuration(ToastViewModel t) => t.IsError ? ToastDuration * 2 : ToastDuration;
    }

    public async Task<string?> PickFolderAsync(string title, string? startPath)
    {
        if (Host?.StorageProvider is not { CanPickFolder: true } storage) return null;

        var start = startPath is not null && Directory.Exists(startPath)
            ? await storage.TryGetFolderFromPathAsync(startPath)
            : null;

        var result = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            SuggestedStartLocation = start,
        });

        return result.Count > 0 ? result[0].TryGetLocalPath() : null;
    }

    public async Task OpenUrlAsync(string url)
    {
        if (UrlOpener is { } opener) await opener(new Uri(url));
        else if (Host?.Launcher is { } launcher) await launcher.LaunchUriAsync(new Uri(url));
    }

    /// <summary>Pede ao usuário onde salvar e grava o texto em UTF-8 com BOM (abre corretamente no Excel).</summary>
    /// <returns>O caminho salvo, ou <c>null</c> se o usuário cancelar.</returns>
    public async Task<string?> SaveTextFileAsync(string title, string suggestedName, string content, string fileTypeName, string pattern)
    {
        if (Host?.StorageProvider is not { CanSave: true } storage) return null;

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = Path.GetExtension(pattern),
            FileTypeChoices = [new FilePickerFileType(fileTypeName) { Patterns = [pattern] }],
            ShowOverwritePrompt = true,
        });
        if (file is null) return null;

        await using var stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        await writer.WriteAsync(content);
        return file.TryGetLocalPath() ?? file.Name;
    }

    public async Task RevealFolderAsync(string path)
    {
        if (Host?.Launcher is { } launcher && Directory.Exists(path)) await launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
    }
}
