namespace MediaOrganizer.App.Tests.Support;

internal static class RepoRoot
{
    public static string Path { get; } = Find();

    public static string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    private static string Find()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(System.IO.Path.Combine(dir.FullName, "MediaOrganizer.slnx"))) return dir.FullName;
        throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }
}
