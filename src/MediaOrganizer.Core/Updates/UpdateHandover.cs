using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using MediaOrganizer.Core.State;

namespace MediaOrganizer.Core.Updates;

/// <summary>
/// A passagem da versão antiga para a nova. Quem troca é a nova, aberta de <c>data/update/</c>, e só depois de a antiga
/// fechar: mexer no arquivo de um programa aberto o derruba.
/// </summary>
public static class UpdateHandover
{
    /// <summary>Seguido de: caminho do app, processo da versão antiga e arquivo de aviso.</summary>
    public const string FinishArgument = "--finish-update";
    public const string DoneArgument = "--updated";
    public const string FailedArgument = "--update-failed";

    private static readonly TimeSpan OpenTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Na versão antiga: abre a nova e volta quando ela avisou. Depois disto, a antiga precisa fechar.</summary>
    /// <exception cref="UpdateException">Nada mudou; a versão antiga pode continuar.</exception>
    public static async Task StartAsync(string program, InstalledApp app, string readyFile, int oldProcessId, CancellationToken ct = default)
    {
        if (await Task.Run(() => Running(app.Executable).Any(p => p.Id != oldProcessId), ct).ConfigureAwait(false))
            throw new UpdateException(UpdateFailure.AnotherWindow);

        Process? process = null;
        try
        {
            File.Delete(readyFile);
            process = Process.Start(
                InstalledApp.ExecutableOf(program, app.Kind),
                [FinishArgument, app.Path, oldProcessId.ToString(CultureInfo.InvariantCulture), readyFile]);

            for (var clock = Stopwatch.StartNew(); ;)
            {
                var exited = process.HasExited; // antes do arquivo: ela pode avisar e fechar em seguida
                if (File.Exists(readyFile)) return;
                if (exited || clock.Elapsed > OpenTimeout) throw new UpdateException(UpdateFailure.DidNotOpen);
                await Task.Delay(100, ct).ConfigureAwait(false);
            }
        }
        catch (Exception e)
        {
            Stop(process);
            if (e is Win32Exception or IOException or UnauthorizedAccessException) throw new UpdateException(UpdateFailure.DidNotOpen, e);
            throw;
        }
        finally
        {
            process?.Dispose();
        }
    }

    /// <summary>Na versão nova, antes de qualquer janela: espera a antiga fechar, troca e abre o app.</summary>
    /// <returns>O código de saída do processo.</returns>
    public static int Finish(string[] args)
    {
        if (args is not [FinishArgument, var target, var id, var readyFile] ||
            !int.TryParse(id, CultureInfo.InvariantCulture, out var oldProcessId) ||
            InstalledApp.Current() is not { } self) return 1;

        // Sem limite de tempo: se a antiga não fecha, nada acontece.
        using (var old = Find(oldProcessId))
        {
            File.WriteAllText(readyFile, "");
            old?.WaitForExit();
        }

        SwapAndOpen(self.Path, target, self.Kind);
        return 0;
    }

    /// <summary>Troca e abre. Se a troca falhar ou a versão nova não abrir no lugar, quem abre é a antiga.</summary>
    internal static void SwapAndOpen(string program, string target, PackageKind kind)
    {
        try
        {
            Replace(program, target);
            if (OpensInPlace(target, kind)) return;
            Restore(target);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Abre o que está no lugar. Sem uma troca completa, ele é o antigo e a cópia pode estar pela metade.
        }

        try
        {
            Retry(() => Open(target, kind, FailedArgument).Dispose());
        }
        catch (Win32Exception)
        {
            // O sistema não abre nem a antiga: ela está no lugar, e não há mais o que fazer daqui.
        }
    }

    /// <summary>Abre a versão nova no lugar e espera a janela dela: ao abrir, ela apaga a cópia da antiga (<see cref="CleanUp"/>).</summary>
    private static bool OpensInPlace(string target, PackageKind kind)
    {
        Process? opened = null;
        try
        {
            Retry(() => opened = Open(target, kind, DoneArgument));
        }
        catch (Win32Exception)
        {
            return false;
        }
        using var process = opened!;

        // No macOS quem abre é o sistema: o programa aparece um pouco depois, em outro processo.
        var running = kind != PackageKind.MacZip;
        for (var clock = Stopwatch.StartNew(); clock.Elapsed < OpenTimeout; Thread.Sleep(250))
        {
            var wasRunning = running;
            running = kind == PackageKind.MacZip ? Running(InstalledApp.ExecutableOf(target, kind)).Count > 0 : !process.HasExited;
            if (!Exists(target + ".old")) return true; // depois de olhar o processo: a janela pode abrir e fechar em seguida
            if (wasRunning && !running) return kind != PackageKind.MacZip && process.ExitCode == 0;
        }
        return running;
    }

    /// <summary>Copia o programa novo para o lugar do antigo, que fica em "&lt;app&gt;.old". Se não der, o antigo continua no lugar.</summary>
    internal static void Replace(string program, string target)
    {
        var (fresh, old) = (target + ".new", target + ".old");
        try
        {
            Delete(fresh);
            if (!Directory.Exists(target))
            {
                File.Copy(program, fresh);
                Delete(old);
                File.Copy(target, old);
                Retry(() => File.Move(fresh, target, overwrite: true));
                return;
            }

            CopyDirectory(program, fresh);
            Delete(old);
            Retry(() => Directory.Move(target, old));
            try
            {
                Directory.Move(fresh, target);
            }
            catch
            {
                Retry(() => Directory.Move(old, target));
                throw;
            }
        }
        catch
        {
            TryDelete(fresh);
            throw;
        }
    }

    /// <summary>Põe a cópia da versão antiga de volta. Sem cópia, não há o que desfazer.</summary>
    internal static void Restore(string target)
    {
        var (fresh, old) = (target + ".new", target + ".old");
        if (File.Exists(old))
        {
            Retry(() => File.Move(old, target, overwrite: true));
            return;
        }
        if (!Directory.Exists(old)) return;

        if (Directory.Exists(target)) Retry(() => Directory.Move(target, fresh));
        Directory.Move(old, target);
        TryDelete(fresh);
    }

    /// <summary>Apaga o que uma atualização deixou: a pasta de download e, ao lado do app, "&lt;app&gt;.new" e "&lt;app&gt;.old".</summary>
    public static void CleanUp(InstalledApp app, string updateDirectory)
    {
        TryDelete(app.Path + ".old"); // avisa quem trocou, que ainda roda da pasta de download, de que já pode fechar
        TryDelete(app.Path + ".new");
        TryDelete(updateDirectory);
    }

    /// <summary>Os processos abertos a partir deste arquivo.</summary>
    internal static IReadOnlyList<Process> Running(string executable)
    {
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        return [.. Process.GetProcesses().Where(p => string.Equals(PathOf(p), executable, comparison))];
    }

    private static string? PathOf(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return null; // de outro usuário, do sistema, ou já fechou
        }
    }

    private static Process? Find(int id)
    {
        try
        {
            return Process.GetProcessById(id);
        }
        catch (ArgumentException)
        {
            return null; // já fechou
        }
    }

    private static void Stop(Process? process)
    {
        try
        {
            process?.Kill(entireProcessTree: true);
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or AggregateException)
        {
            // Já fechou.
        }
    }

    /// <returns>O programa aberto ou, no macOS, o "open", que já terminou.</returns>
    private static Process Open(string target, PackageKind kind, string argument)
    {
        if (kind != PackageKind.MacZip) return Process.Start(target, [argument]);

        var open = Process.Start("/usr/bin/open", OpenArguments(target, argument, Environment.GetEnvironmentVariable(DataPaths.EnvironmentVariable)));
        open.WaitForExit();
        if (open.ExitCode == 0) return open;
        open.Dispose();
        throw new Win32Exception("O sistema não abriu o app.");
    }

    /// <param name="dataDirectory">
    /// A pasta de dados escolhida pela variável de ambiente, que o "open" não repassa sozinho. Vai com o caminho completo,
    /// porque o app abre com "/" como pasta atual.
    /// </param>
    internal static string[] OpenArguments(string target, string argument, string? dataDirectory)
    {
        string[] data = dataDirectory is { Length: > 0 } ? ["--env", $"{DataPaths.EnvironmentVariable}={Path.GetFullPath(dataDirectory)}"] : [];
        return ["-n", target, .. data, "--args", argument];
    }

    /// <summary>No Windows o antivírus pode segurar o arquivo por um instante, depois de gravado ou quando o programa fecha.</summary>
    internal static void Retry(Action action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception e) when (attempt < 20 && (e is IOException or UnauthorizedAccessException or Win32Exception))
            {
                Thread.Sleep(250);
            }
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source)) File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        foreach (var folder in Directory.EnumerateDirectories(source)) CopyDirectory(folder, Path.Combine(destination, Path.GetFileName(folder)));
    }

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    private static void Delete(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        else File.Delete(path);
    }

    private static void TryDelete(string path)
    {
        try
        {
            Retry(() => Delete(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Continua em uso: a próxima atualização limpa.
        }
    }
}
