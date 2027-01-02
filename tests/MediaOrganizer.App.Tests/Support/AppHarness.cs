using System.Diagnostics;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using MediaOrganizer.App.Services;
using MediaOrganizer.App.ViewModels;
using MediaOrganizer.App.Views;
using MediaOrganizer.Core.State;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using SkiaSharp;

namespace MediaOrganizer.App.Tests.Support;

/// <summary>O app inteiro (serviços e janela de verdade) sobre uma biblioteca temporária e uma rede falsa.</summary>
internal sealed class AppHarness : IDisposable
{
    private readonly ServiceProvider _services;

    public AppHarness(Action<AppHarness>? arrange = null, int width = 1280, int height = 820, AppTheme theme = AppTheme.Light,
        Action<AppSettings>? settings = null, Action<IServiceCollection>? services = null, IReadOnlyList<string>? args = null)
    {
        Net = new FakeNet(Tmdb);
        arrange?.Invoke(this);

        _services = ServiceRegistration.Build(Library.Data, s =>
        {
            s.ConfigureHttpClientDefaults(b => b.ConfigurePrimaryHttpMessageHandler(() => Net));
            s.ConfigureAll<HttpStandardResilienceOptions>(o => o.Retry.Delay = TimeSpan.FromMilliseconds(1));
            services?.Invoke(s);
        });
        Get<SettingsStore>().Update(s =>
        {
            s.TmdbApiKey = "test-key";
            s.LastLibraryPath = Library.Root;
            s.Theme = theme;
            settings?.Invoke(s);
        });

        Get<ShellServices>().UrlOpener = url =>
        {
            OpenedUrls.Add(url.ToString());
            return Task.CompletedTask;
        };
        Window = App.CreateWindow(_services, args);
        (Window.Width, Window.Height) = (width, height);
        Shell = Get<MainWindowViewModel>();
        Window.Show();
        Pump();
    }

    public TempLibrary Library { get; } = new();
    public FakeTmdb Tmdb { get; } = new();
    public FakeNet Net { get; }
    public MainWindow Window { get; }
    public MainWindowViewModel Shell { get; }

    /// <summary>Os endereços que o app mandou abrir no navegador.</summary>
    public List<string> OpenedUrls { get; } = [];

    public T Get<T>() where T : notnull => _services.GetRequiredService<T>();

    public void Go(Page page)
    {
        Shell.SelectedNav = Shell.NavItems.First(n => n.Page == page);
        Pump();
    }

    /// <summary>Processa o que está na fila da interface e desenha um quadro.</summary>
    public static void Pump()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    public static async Task WaitAsync(Func<bool> condition, Func<string>? failure = null)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), failure?.Invoke() ?? "A condição esperada não aconteceu em 5 s.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
            Pump();
        }
        Pump();
    }

    /// <summary>Guarda a tela em <c>artifacts/telas/</c> (fora do git) para conferência visual.</summary>
    public void Shot(string name) => Shot(Window, name);

    public static void Shot(Avalonia.Controls.TopLevel window, string name) =>
        Save(window, Path.Combine(Directory.CreateDirectory(RepoRoot.Combine("artifacts", "telas")).FullName, name + ".png"));

    /// <summary>Guarda a tela num arquivo PNG.</summary>
    public void Save(string path) => Save(Window, path);

    private static void Save(Avalonia.Controls.TopLevel window, string path)
    {
        Pump();
        using var frame = window.CaptureRenderedFrame()!;
        frame.Save(path, new PngBitmapEncoderOptions());
    }

    public static byte[] SolidImage(int width, int height, Color color)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(new SKColor(color.R, color.G, color.B, color.A));
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    public void Dispose()
    {
        Window.Close();
        _services.Dispose();
        Net.Dispose();
        Tmdb.Dispose();
        Library.Dispose();
    }
}
