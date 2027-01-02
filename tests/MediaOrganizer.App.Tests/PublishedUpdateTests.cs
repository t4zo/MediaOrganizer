using System.Diagnostics;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.Core.Tests;
using MediaOrganizer.Core.Updates;

namespace MediaOrganizer.App.Tests;

/// <summary>
/// Troca um programa publicado de verdade, aberto na tela. Precisa do caminho dele em <c>MEDIAORGANIZER_PUBLISHED</c>
/// (se for relativo, a partir da raiz do repositório) e de <c>-explicit only</c>; o CI faz isso nos três sistemas.
/// </summary>
public sealed class PublishedUpdateTests : IDisposable
{
    private static readonly DateTime Old = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly TempLibrary _library = new();

    /// <summary>No Windows, um programa que acabou de fechar ainda segura o próprio arquivo por um instante.</summary>
    public void Dispose() => UpdateHandover.Retry(_library.Dispose);

    [Fact(Explicit = true)]
    public async Task UpdatesForReal()
    {
        var ct = TestContext.Current.CancellationToken;
        var published = Path.GetFullPath(Environment.GetEnvironmentVariable("MEDIAORGANIZER_PUBLISHED") ?? throw new InvalidOperationException("Falta MEDIAORGANIZER_PUBLISHED."), RepoRoot.Path);
        // No macOS a pasta temporária é um atalho: os processos aparecem com o caminho real.
        var root = OperatingSystem.IsMacOS() && !_library.Root.StartsWith("/private", StringComparison.Ordinal) ? "/private" + _library.Root : _library.Root;
        var app = Install(published, Path.Combine(root, "app"), "Meu Organizador");
        var program = Install(published, Path.Combine(root, "novo"), "MediaOrganizer");
        File.SetLastWriteTimeUtc(app.Executable, Old);
        try
        {
            using var old = Process.Start(new ProcessStartInfo(app.Executable) { Environment = { ["MEDIAORGANIZER_DATA"] = null } })!;
            await UntilAsync(() => Directory.Exists(Path.Combine(root, "app", "data")), "o app não abriu", ct);

            await UpdateHandover.StartAsync(program.Path, app, Path.Combine(root, "pronto"), old.Id, ct);
            Assert.Equal(Old, File.GetLastWriteTimeUtc(app.Executable)); // com a antiga aberta, nada muda
            old.Kill();
            await old.WaitForExitAsync(ct);

            await UntilAsync(() => UpdateHandover.Running(app.Executable).Count == 1, "a versão nova não abriu no lugar", ct);
            Assert.NotEqual(Old, File.GetLastWriteTimeUtc(app.Executable));
            await UntilAsync(() => UpdateHandover.Running(program.Executable).Count == 0, "a que trocou não fechou", ct);
            Assert.Equal(["data", Path.GetFileName(app.Path)], Directory.GetFileSystemEntries(Path.Combine(root, "app")).Select(Path.GetFileName).Order());
        }
        finally
        {
            foreach (var process in UpdateHandover.Running(app.Executable).Concat(UpdateHandover.Running(program.Executable)))
            {
                process.Kill();
                await process.WaitForExitAsync(ct);
            }
        }
    }

    private static async Task UntilAsync(Func<bool> condition, string problem, CancellationToken ct)
    {
        for (var clock = Stopwatch.StartNew(); !condition(); await Task.Delay(100, ct))
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), problem);
    }

    private static InstalledApp Install(string published, string folder, string name)
    {
        var app = OperatingSystem.IsWindows() ? new InstalledApp(Path.Combine(folder, name + ".exe"), PackageKind.WindowsExe, "")
            : OperatingSystem.IsMacOS() ? new InstalledApp(Path.Combine(folder, name + ".app"), PackageKind.MacZip, "")
            : new InstalledApp(Path.Combine(folder, name), PackageKind.LinuxTarGz, "");
        Directory.CreateDirectory(Path.GetDirectoryName(app.Executable)!);
        File.Copy(published, app.Executable);
        if (OperatingSystem.IsMacOS())
        {
            var plist = File.ReadAllText(RepoRoot.Combine("build", "macos", "Info.plist")).Replace("$(VERSION)", "1.0.0", StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(app.Path, "Contents", "Info.plist"), plist);
            using var sign = Process.Start("codesign", ["--force", "--deep", "--sign", "-", app.Path]);
            sign.WaitForExit();
            Assert.Equal(0, sign.ExitCode);
        }
        return app;
    }
}
