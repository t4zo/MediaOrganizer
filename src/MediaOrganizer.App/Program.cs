using Avalonia;
using MediaOrganizer.Core.Updates;

namespace MediaOrganizer.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Aberto só para trocar a versão antiga: sem janela e sem tocar na pasta de dados.
        if (args is [UpdateHandover.FinishArgument, ..]) return UpdateHandover.Finish(args);
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Usado também pelo designer do Avalonia.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
