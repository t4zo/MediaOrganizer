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
            if (desktop.Args?.Contains("--vidro") == true)
            {
                desktop.MainWindow = new GlassCheckWindow();
            }
            else
            {
                _services = ServiceRegistration.Build(DataPaths.Resolve());
                desktop.MainWindow = CreateWindow(_services);
                desktop.Exit += (_, _) => _services.Dispose();
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Cria a janela já com o tema salvo, para ela não piscar no tema errado.</summary>
    internal static MainWindow CreateWindow(IServiceProvider services)
    {
        AppThemes.Apply(services.GetRequiredService<SettingsStore>().Current.Theme);
        var window = new MainWindow { DataContext = services.GetRequiredService<MainWindowViewModel>() };
        services.GetRequiredService<ShellServices>().Host = window;
        return window;
    }
}
