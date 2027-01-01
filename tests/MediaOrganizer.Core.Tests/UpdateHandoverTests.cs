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
        Assert.Equal(["Meu Organizador"], Names("app"));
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

        Assert.Equal(["X.app/Contents/Info.plist", "X.app/Contents/MacOS/MediaOrganizer"], Names("app"));
        var executable = Path.Combine(_library.Root, "app", "X.app", "Contents", "MacOS", "MediaOrganizer");
        Assert.Equal("nova", File.ReadAllText(executable));
        if (!OperatingSystem.IsWindows()) Assert.Equal(Executable, File.GetUnixFileMode(executable));
        Assert.Equal(["X.app"], Directory.GetFileSystemEntries(Path.Combine(_library.Root, "app")).Select(Path.GetFileName));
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
