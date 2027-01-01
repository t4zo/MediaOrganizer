using System.Runtime.InteropServices;
using MediaOrganizer.Core.Updates;

namespace MediaOrganizer.Core.Tests;

public sealed class InstalledAppTests : IDisposable
{
    private readonly TempLibrary _library = new();

    public void Dispose() => _library.Dispose();

    private InstalledApp? From(string relativePath, string system, Architecture architecture)
    {
        var program = _library.File(relativePath);
        return InstalledApp.From(program, Path.GetDirectoryName(program)!, OSPlatform.Create(system), architecture);
    }

    [Theory]
    [InlineData("Meu App.exe", "WINDOWS", Architecture.X64, "Meu App.exe", PackageKind.WindowsExe, "MediaOrganizer-windows-x64.exe")]
    [InlineData("organizador", "LINUX", Architecture.X64, "organizador", PackageKind.LinuxTarGz, "MediaOrganizer-linux-x64.tar.gz")]
    [InlineData("Nome.app/Contents/MacOS/MediaOrganizer", "OSX", Architecture.Arm64, "Nome.app", PackageKind.MacZip, "MediaOrganizer-macos-arm64.zip")]
    [InlineData("Nome.app/Contents/MacOS/MediaOrganizer", "OSX", Architecture.X64, "Nome.app", PackageKind.MacZip, "MediaOrganizer-macos-x64.zip")]
    public void KnowsItsPackage(string program, string system, Architecture architecture, string path, PackageKind kind, string asset) =>
        Assert.Equal(new InstalledApp(Path.Combine(_library.Root, path), kind, asset), From(program, system, architecture));

    [Theory]
    [InlineData("MediaOrganizer", "LINUX", Architecture.Arm64)]
    [InlineData("MediaOrganizer.exe", "WINDOWS", Architecture.Arm64)]
    [InlineData("MediaOrganizer", "OSX", Architecture.Arm64)] // fora de um .app
    public void DoesNotReplaceWhatItDoesNotKnow(string program, string system, Architecture architecture) =>
        Assert.Null(From(program, system, architecture));

    [Fact]
    public void DoesNotReplaceTheSourceCodeBuild()
    {
        _library.File("MediaOrganizer.dll");

        Assert.Null(From("MediaOrganizer", "LINUX", Architecture.X64));
        Assert.Null(InstalledApp.From(null, _library.Root, OSPlatform.Linux, Architecture.X64));
    }

    [Fact]
    public void OnlyAWritableFolderCanBeUpdated()
    {
        Assert.True(new InstalledApp(_library.File("app/MediaOrganizer"), PackageKind.LinuxTarGz, "").CanBeReplaced());

        // Um arquivo no lugar da pasta: nada pode ser criado ali, nem pelo administrador.
        Assert.False(new InstalledApp(Path.Combine(_library.File("arquivo"), "MediaOrganizer"), PackageKind.LinuxTarGz, "").CanBeReplaced());
    }
}
