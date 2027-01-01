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

        string result;
        try
        {
            Replace(self.Path, target);
            result = DoneArgument;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            result = FailedArgument;
        }
        Open(target, self.Kind, result);
        return 0;
    }

    /// <summary>Copia o programa novo para o lugar do antigo. Se não der, o antigo continua lá.</summary>
    internal static void Replace(string program, string target)
    {
        var (fresh, old) = (target + ".new", target + ".old");
        try
        {
            Delete(fresh);
            if (!Directory.Exists(target))
            {
                File.Copy(program, fresh);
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
                Directory.Move(old, target);
                throw;
            }
        }
        catch
        {
            TryDelete(fresh);
            throw;
        }
        TryDelete(old); // se não der, o app apaga ao abrir
    }

    /// <summary>Apaga o que uma atualização deixou: a pasta de download e, ao lado do app, "&lt;app&gt;.new" e "&lt;app&gt;.old".</summary>
    public static void CleanUp(InstalledApp app, string updateDirectory)
    {
        TryDelete(updateDirectory);
        TryDelete(app.Path + ".new");
        TryDelete(app.Path + ".old");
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

    private static void Open(string target, PackageKind kind, string argument)
    {
        if (kind != PackageKind.MacZip)
        {
            using var _ = Process.Start(target, [argument]);
            return;
        }

        // O "open" não repassa as variáveis de ambiente.
        string[] data = Environment.GetEnvironmentVariable(DataPaths.EnvironmentVariable) is { Length: > 0 } custom
            ? ["--env", $"{DataPaths.EnvironmentVariable}={custom}"]
            : [];
        using var open = Process.Start("/usr/bin/open", ["-n", target, .. data, "--args", argument]);
        open.WaitForExit();
    }

    /// <summary>No Windows o antivírus pode segurar o arquivo por um instante depois que o programa fecha.</summary>
    private static void Retry(Action move)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                move();
                return;
            }
            catch (Exception e) when (attempt < 20 && (e is IOException or UnauthorizedAccessException))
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

    private static void Delete(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        else File.Delete(path);
    }

    private static void TryDelete(string path)
    {
        try
        {
            Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Ainda em uso: some numa próxima abertura.
        }
    }
}
