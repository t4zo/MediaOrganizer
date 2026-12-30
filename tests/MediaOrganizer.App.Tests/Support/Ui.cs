using Avalonia;
using Avalonia.Headless;

[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)] // uma sessão de interface para o projeto inteiro

namespace MediaOrganizer.App.Tests.Support;

/// <summary>Roda o teste na thread de interface de um Avalonia sem janela real, desenhando com o Skia.</summary>
internal static class Ui
{
    private static readonly Lazy<HeadlessUnitTestSession> Session = new(() => HeadlessUnitTestSession.StartNew(typeof(TestApp)));

    public static Task Run(Action test) => Session.Value.Dispatch(test, TestContext.Current.CancellationToken);

    public static Task Run(Func<Task> test) => Session.Value.Dispatch(
        async () =>
        {
            await test();
            return true;
        },
        TestContext.Current.CancellationToken);

    private static class TestApp
    {
        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
