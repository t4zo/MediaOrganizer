using System.Runtime.InteropServices;
using MediaOrganizer.Core.State;

namespace MediaOrganizer.Core.Updates;

public enum PackageKind { WindowsExe, LinuxTarGz, MacZip }

/// <summary>O programa como está instalado: o executável ou, no macOS, o pacote <c>.app</c>.</summary>
/// <param name="AssetName">O arquivo da versão publicada que serve para este sistema.</param>
public sealed record InstalledApp(string Path, PackageKind Kind, string AssetName)
{
    /// <summary>O arquivo que o sistema executa. Dentro do <c>.app</c> ele se chama sempre assim, com qualquer nome do pacote.</summary>
    internal string Executable => ExecutableOf(Path, Kind);

    internal static string ExecutableOf(string path, PackageKind kind) =>
        kind == PackageKind.MacZip ? System.IO.Path.Combine(path, "Contents", "MacOS", "MediaOrganizer") : path;

    /// <summary>O app em execução, ou <c>null</c> se ele não sabe se trocar.</summary>
    public static InstalledApp? Current()
    {
        var system = OperatingSystem.IsWindows() ? OSPlatform.Windows : OperatingSystem.IsMacOS() ? OSPlatform.OSX : OSPlatform.Linux;
        return From(Environment.ProcessPath, AppContext.BaseDirectory, system, RuntimeInformation.ProcessArchitecture);
    }

    /// <returns><c>null</c> para o que não é publicado: código-fonte, outro processador, macOS fora de um <c>.app</c>.</returns>
    public static InstalledApp? From(string? processPath, string baseDirectory, OSPlatform system, Architecture architecture)
    {
        // O programa publicado é um arquivo só; com a DLL ao lado, ele veio do código-fonte.
        if (processPath is null || File.Exists(System.IO.Path.Combine(baseDirectory, "MediaOrganizer.dll"))) return null;

        if (system == OSPlatform.Windows && architecture == Architecture.X64) return new(processPath, PackageKind.WindowsExe, "MediaOrganizer-windows-x64.exe");
        if (system == OSPlatform.Linux && architecture == Architecture.X64) return new(processPath, PackageKind.LinuxTarGz, "MediaOrganizer-linux-x64.tar.gz");
        if (system != OSPlatform.OSX || DataPaths.AppBundle(System.IO.Path.GetDirectoryName(processPath)!) is not { } bundle) return null;
        return architecture switch
        {
            Architecture.Arm64 => new(bundle.FullName, PackageKind.MacZip, "MediaOrganizer-macos-arm64.zip"),
            Architecture.X64 => new(bundle.FullName, PackageKind.MacZip, "MediaOrganizer-macos-x64.zip"),
            _ => null,
        };
    }

    /// <summary>Dá para gravar na pasta onde ele está? Aberto direto de um download, o macOS o roda de uma cópia só de leitura.</summary>
    public bool CanBeReplaced() => DataPaths.IsWritable(System.IO.Path.GetDirectoryName(Path)!);
}
