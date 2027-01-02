using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.App.Views;
using MediaOrganizer.Core.State;
using Microsoft.Extensions.DependencyInjection;

namespace MediaOrganizer.App;

public sealed partial class App : Application
{
    private ServiceProvider? _services;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _services = ServiceRegistration.Build(DataPaths.Resolve());
            desktop.MainWindow = CreateWindow(_services, desktop.Args);
            desktop.Exit += (_, _) => _services.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Cria a janela já com o tema salvo, para ela não piscar no tema errado.</summary>
    /// <param name="args">Os argumentos do programa: depois de uma atualização, dizem como ela foi.</param>
    internal static MainWindow CreateWindow(IServiceProvider services, IReadOnlyList<string>? args = null)
    {
        AppThemes.Apply(services.GetRequiredService<SettingsStore>().Current.Theme);
        var window = new MainWindow { DataContext = services.GetRequiredService<MainWindowViewModel>() };
        services.GetRequiredService<ShellServices>().Host = window;
        // Sem esperar: abrir o app não depende da rede.
        window.Opened += async (_, _) => await services.GetRequiredService<UpdateViewModel>().StartAsync(args ?? []);
        return window;
    }
}
