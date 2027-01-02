using System.Diagnostics;
using MediaOrganizer.Core.Updates;

namespace MediaOrganizer.Core.Tests;

public sealed class UpdateHandoverTests : IDisposable
{
    private const UnixFileMode Executable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private readonly TempLibrary _library = new();

    public void Dispose() => _library.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Write(string relativePath, string content, bool executable = false)
    {
        var path = _library.File(relativePath);
        File.WriteAllText(path, content);
        if (executable && !OperatingSystem.IsWindows()) File.SetUnixFileMode(path, Executable);
        return path;
    }

    private string[] Names(string relativePath = "")
    {
        var folder = Path.Combine(_library.Root, relativePath);
        return [.. Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories)
            .Where(File.Exists).Select(f => Path.GetRelativePath(folder, f).Replace('\\', '/')).Order(StringComparer.Ordinal)];
    }

    [Fact]
    public void ReplacingAFileKeepsItsNameAndPermission()
    {
        var target = Write("app/Meu Organizador", "antiga", executable: true);
        var program = Write("novo/MediaOrganizer", "nova", executable: true);

        UpdateHandover.Replace(program, target);

        Assert.Equal("nova", File.ReadAllText(target));
        Assert.Equal(["Meu Organizador", "Meu Organizador.old"], Names("app"));
        Assert.Equal("antiga", File.ReadAllText(target + ".old")); // até a nova abrir
        Assert.True(File.Exists(program)); // a nova ainda está rodando de lá
        if (!OperatingSystem.IsWindows()) Assert.Equal(Executable, File.GetUnixFileMode(target));
    }

    [Fact]
    public void ReplacingAnAppFolderTakesEverything()
    {
        Write("app/X.app/Contents/MacOS/MediaOrganizer", "antiga", executable: true);
        Write("app/X.app/Contents/Resources/so-na-antiga", "");
        Write("novo/Y.app/Contents/MacOS/MediaOrganizer", "nova", executable: true);
        Write("novo/Y.app/Contents/Info.plist", "");

        UpdateHandover.Replace(Path.Combine(_library.Root, "novo", "Y.app"), Path.Combine(_library.Root, "app", "X.app"));

        Assert.Equal(["X.app.old/Contents/MacOS/MediaOrganizer", "X.app.old/Contents/Resources/so-na-antiga", "X.app/Contents/Info.plist", "X.app/Contents/MacOS/MediaOrganizer"], Names("app"));
        var executable = Path.Combine(_library.Root, "app", "X.app", "Contents", "MacOS", "MediaOrganizer");
        Assert.Equal("nova", File.ReadAllText(executable));
        if (!OperatingSystem.IsWindows()) Assert.Equal(Executable, File.GetUnixFileMode(executable));

        UpdateHandover.Restore(Path.Combine(_library.Root, "app", "X.app"));

        Assert.Equal(["X.app/Contents/MacOS/MediaOrganizer", "X.app/Contents/Resources/so-na-antiga"], Names("app"));
        Assert.Equal("antiga", File.ReadAllText(executable));
    }

    [Theory]
    [InlineData("app/MediaOrganizer", "app/MediaOrganizer")]
    [InlineData("app/X.app/Contents/MacOS/MediaOrganizer", "app/X.app")]
    public void AFailedReplacementKeepsTheOldOne(string file, string target)
    {
        Write(file, "antiga");

        Assert.ThrowsAny<IOException>(() => UpdateHandover.Replace(Path.Combine(_library.Root, "não existe"), Path.Combine(_library.Root, target)));

        Assert.Equal([file], Names());
        Assert.Equal("antiga", File.ReadAllText(Path.Combine(_library.Root, file)));
    }

    /// <summary>Um programa que anota como foi aberto.</summary>
    private static string Script(string name, string then) => $"#!/bin/sh\necho {name} $1 >> \"$(dirname \"$0\")/aberturas\"\n{then}\n";

    /// <summary>A troca deu certo, mas o sistema recusa a versão nova no lugar definitivo ou ela quebra ao abrir.</summary>
    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "exit 134")]
    public async Task IfTheNewOneDoesNotOpenInPlaceTheOldOneComesBack(bool starts, string then)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Usa um script de shell.");
        var old = Script("antiga", "");
        var target = Write("app/Nome", old, executable: true);
        var program = Write("novo/MediaOrganizer", Script("nova", then), executable: starts);

        UpdateHandover.SwapAndOpen(program, target, PackageKind.LinuxTarGz);

        var openings = Path.Combine(_library.Root, "app", "aberturas");
        string[] expected = starts ? ["nova --updated", "antiga --update-failed"] : ["antiga --update-failed"];
        for (var i = 0; i < 50 && (!File.Exists(openings) || (await File.ReadAllLinesAsync(openings, Ct)).Length < expected.Length); i++) await Task.Delay(100, Ct);
        Assert.Equal(expected, await File.ReadAllLinesAsync(openings, Ct));
        Assert.Equal(["Nome", "aberturas"], Names("app"));
        Assert.Equal(old, await File.ReadAllTextAsync(target, Ct));
        if (!OperatingSystem.IsWindows()) Assert.Equal(Executable, File.GetUnixFileMode(target));
    }

    /// <summary>Sem troca, o que está em ".old" não serve: pode ser uma cópia pela metade ou de outra vez.</summary>
    [Fact]
    public void WithoutASwapTheCopyIsNotUsed()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Usa um script de shell.");
        var old = Script("antiga", "");
        var target = Write("app/Nome", old, executable: true);
        Write("app/Nome.old", "pela metade");

        UpdateHandover.SwapAndOpen(Path.Combine(_library.Root, "não existe"), target, PackageKind.LinuxTarGz);

        Assert.Equal(old, File.ReadAllText(target));
    }

    /// <summary>A janela da versão nova abriu quando ela apaga a cópia da antiga.</summary>
    [Fact]
    public void WhenTheNewOneOpensItStays()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Usa um script de shell.");
        var target = Write("app/Nome", "antiga", executable: true);
        var program = Write("novo/MediaOrganizer", Script("nova", "sleep 0.5; rm \"$0.old\"; exit 1"), executable: true);

        UpdateHandover.SwapAndOpen(program, target, PackageKind.LinuxTarGz);

        Assert.Equal(["Nome", "aberturas"], Names("app"));
        Assert.Equal(["nova --updated"], File.ReadAllLines(Path.Combine(_library.Root, "app", "aberturas")));
        Assert.Contains("nova", File.ReadAllText(target), StringComparison.Ordinal);
    }

    /// <summary>Quem trocou ainda está rodando de lá quando a versão nova abre, e o Windows não deixa apagar.</summary>
    [Fact]
    public async Task CleanUpWaitsForWhoIsStillClosing()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Só o Windows impede de apagar um arquivo em uso.");
        var target = Write("Nome", "");
        Write("Nome.old", "");
        var update = Path.Combine(_library.Root, "update");
        var held = new FileStream(Write("update/MediaOrganizer.exe", ""), FileMode.Open, FileAccess.Read, FileShare.None);

        var cleaning = Task.Run(() => UpdateHandover.CleanUp(new InstalledApp(target, PackageKind.WindowsExe, ""), update), Ct);
        await Task.Delay(500, Ct);
        Assert.False(File.Exists(target + ".old")); // é o sinal para ele fechar
        await held.DisposeAsync();
        await cleaning;

        Assert.Equal(["Nome"], Names());
    }

    /// <summary>O antivírus pode segurar a cópia da versão antiga por um instante, logo quando a nova abre.</summary>
    [Fact]
    public async Task CleanUpInsistsOnACopyThatIsHeld()
    {
        Assert.SkipWhen(!OperatingSystem.IsWindows() && Environment.IsPrivilegedProcess, "O administrador apaga mesmo sem permissão.");
        var target = Write("app/Nome", "");
        Write("app/Nome.old", "");
        Write("app/Nome.new", "");
        Write("update/MediaOrganizer", "");
        var release = Hold("app/Nome.old", "app/Nome.new");

        var cleaning = Task.Run(() => UpdateHandover.CleanUp(new InstalledApp(target, PackageKind.LinuxTarGz, ""), Path.Combine(_library.Root, "update")), Ct);
        await Task.Delay(500, Ct);
        release();
        await cleaning;

        Assert.Equal(["app/Nome"], Names());
    }

    /// <summary>Não deixa apagar estes arquivos, todos da mesma pasta, até a função devolvida ser chamada.</summary>
    private Action Hold(params string[] relativePaths)
    {
        var paths = relativePaths.Select(p => Path.Combine(_library.Root, p)).ToList();
        if (OperatingSystem.IsWindows())
        {
            var held = paths.Select(p => new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.None)).ToList();
            return () => held.ForEach(f => f.Dispose());
        }
        var folder = Path.GetDirectoryName(paths[0])!;
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        return () =>
        {
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(folder, Executable);
        };
    }

    [Fact]
    public void CleanUpTouchesOnlyWhatIsOurs()
    {
        var target = Write("Nome", "");
        Write("Nome.new", "");
        Write("Nome.old/Contents/algo", "");
        Write("Nome.old.txt", "");
        Write("Outro.old", "");
        Write("data/settings.json", "");
        Write("data/update/pacote.part", "");

        UpdateHandover.CleanUp(new InstalledApp(target, PackageKind.LinuxTarGz, ""), Path.Combine(_library.Root, "data", "update"));

        Assert.Equal(["Nome", "Nome.old.txt", "Outro.old", "data/settings.json"], Names());
    }

    /// <summary>No macOS o sistema abre o app com "/" como pasta atual: um caminho relativo apontaria para outro lugar.</summary>
    [Fact]
    public void OnMacTheDataFolderGoesAsAFullPath()
    {
        Assert.Equal(["-n", "/Applications/X.app", "--env", $"MEDIAORGANIZER_DATA={Path.GetFullPath("dados")}", "--args", "--updated"],
            UpdateHandover.OpenArguments("/Applications/X.app", UpdateHandover.DoneArgument, "dados"));
        Assert.Equal(["-n", "/Applications/X.app", "--args", "--updated"], UpdateHandover.OpenArguments("/Applications/X.app", UpdateHandover.DoneArgument, null));
    }

    private Task StartAsync(string program, string? target = null) =>
        UpdateHandover.StartAsync(program, new InstalledApp(target ?? Path.Combine(_library.Root, "Nome"), PackageKind.LinuxTarGz, ""), Ready, 4321, Ct);

    private string Ready => Path.Combine(_library.Root, "pronto");

    [Fact]
    public async Task AProgramThatClosesAtOnceDidNotOpen()
    {
        var program = OperatingSystem.IsWindows() ? Path.Combine(Environment.SystemDirectory, "where.exe")
            : File.Exists("/bin/false") ? "/bin/false" : "/usr/bin/false";
        var clock = Stopwatch.StartNew();

        Assert.Equal(UpdateFailure.DidNotOpen, (await Assert.ThrowsAsync<UpdateException>(() => StartAsync(program))).Failure);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"Levou {clock.Elapsed}.");

        var missing = Path.Combine(_library.Root, "não existe");
        Assert.Equal(UpdateFailure.DidNotOpen, (await Assert.ThrowsAsync<UpdateException>(() => StartAsync(missing))).Failure);
    }

    [Fact]
    public async Task ReturnsWhenTheNewOneIsReady()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Usa um script de shell.");
        var program = Write("nova", "#!/bin/sh\nprintf '%s\\n' \"$@\" > \"$4.tmp\" && mv \"$4.tmp\" \"$4\"\n", executable: true);

        await StartAsync(program);

        Assert.Equal(["--finish-update", Path.Combine(_library.Root, "Nome"), "4321", Ready], await File.ReadAllLinesAsync(Ready, Ct));
    }

    [Fact]
    public async Task AnotherWindowIsNoticed()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Copia um programa do sistema, o que o macOS não deixa rodar.");
        var target = _library.File("Meu Organizador");
        File.Copy("/bin/sh", target, overwrite: true);
        var program = Write("nova", "#!/bin/sh\ntouch \"$4\"\n", executable: true);
        using var other = Process.Start(new ProcessStartInfo(target, ["-c", "read fim"]) { RedirectStandardInput = true })!;
        try
        {
            Assert.Equal(UpdateFailure.AnotherWindow, (await Assert.ThrowsAsync<UpdateException>(() => StartAsync(program, target))).Failure);
            Assert.False(File.Exists(Ready));
        }
        finally
        {
            other.Kill();
        }
    }
}
