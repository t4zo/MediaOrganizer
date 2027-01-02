using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.App.Services;
using MediaOrganizer.Core.State;
using Microsoft.Extensions.DependencyInjection;

namespace MediaOrganizer.App.ViewModels;

public sealed record NavItem(Page Page, string Title, Avalonia.Media.Geometry Icon);

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly IServiceProvider _services;
    private readonly SettingsStore _settings;

    public MainWindowViewModel(IServiceProvider services, ShellServices shell, SettingsStore settings, ImageLoader images, UpdateViewModel updates)
    {
        _services = services;
        _settings = settings;
        Shell = shell;
        Images = images;
        Updates = updates;
        settings.SaveFailed += e => OnUiThread(() => shell.ShowToast($"Não foi possível gravar as configurações: {e.Message}", isError: true));
        shell.NavigationRequested += page => SelectedNav = NavItems.First(n => n.Page == page);

        if (string.IsNullOrWhiteSpace(settings.Current.TmdbApiKey) && !settings.Current.SkipTmdbKey)
        {
            CurrentPage = services.GetRequiredService<OnboardingViewModel>();
            IsOnboarding = true;
        }
        else
        {
            SelectedNav = NavItems[0];
        }
    }

    private static void OnUiThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess()) action();
        else Dispatcher.UIThread.Post(action);
    }

    public ShellServices Shell { get; }

    public ImageLoader Images { get; }

    public UpdateViewModel Updates { get; }

    public IReadOnlyList<NavItem> NavItems { get; } =
    [
        new(Page.Organize, "Organizar", Icons.Folder),
        new(Page.Collection, "Coleção", Icons.Checklist),
        new(Page.Subtitles, "Legendas", Icons.Subtitle),
        new(Page.History, "Histórico", Icons.History),
        new(Page.Settings, "Configurações", Icons.Settings),
    ];

    [ObservableProperty]
    public partial NavItem? SelectedNav { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageArt))]
    public partial object? CurrentPage { get; private set; }

    public PageArt? PageArt => (CurrentPage as IHasPageArt)?.Art;

    [ObservableProperty]
    public partial bool IsOnboarding { get; private set; }

    partial void OnSelectedNavChanged(NavItem? value)
    {
        CommitEdits();
        if (value is null) return;
        IsOnboarding = false;
        CurrentPage = value.Page switch
        {
            Page.Collection => _services.GetRequiredService<CollectionViewModel>().Refreshed(),
            Page.Subtitles => _services.GetRequiredService<SubtitlesViewModel>(),
            Page.History => _services.GetRequiredService<HistoryViewModel>().Refreshed(),
            Page.Settings => _services.GetRequiredService<SettingsViewModel>().Reloaded(),
            _ => _services.GetRequiredService<OrganizeViewModel>().Refreshed(),
        };
    }

    /// <summary>Grava o texto que ainda está sendo editado: trocar de tela não tira o foco do campo antes.</summary>
    public void CommitEdits() => (CurrentPage as ICommitsEdits)?.CommitEdits();

    /// <summary>A janela pode ter passado a noite aberta.</summary>
    public void WindowActivated() => (CurrentPage as CollectionViewModel)?.Refreshed();

    /// <summary>Última chance de gravar: o que está em edição e o que não pôde ser gravado antes.</summary>
    public void SaveBeforeClosing()
    {
        CommitEdits();
        _settings.SavePending();
    }

    /// <summary>Esc fecha o diálogo aberto; sem diálogo, volta da vista aberta na página.</summary>
    [RelayCommand]
    private void CloseDialog()
    {
        if (Shell.Dialog is { } dialog) dialog.Cancel();
        else (CurrentPage as IHandlesBack)?.TryGoBack();
    }
}
