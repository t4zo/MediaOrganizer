using System.Reflection;

namespace MediaOrganizer.Core;

/// <summary>A versão do app, lida do programa compilado. Ela é definida em <c>Directory.Build.props</c>.</summary>
public static class AppVersion
{
    /// <summary>Sempre três partes: o programa traz 1.5.0.0, e para o .NET isso é maior que 1.5.0.</summary>
    public static Version Current { get; } = ThreeParts(typeof(AppVersion).Assembly.GetName().Version!);

    /// <summary>"1.5.0" ou, em um pré-lançamento, "1.5.0-rc.1"; <see cref="Current"/> não guarda essa diferença.</summary>
    public static string Text => Compiled.Text;

    public static bool IsPreRelease => Compiled.IsPreRelease;

    private static readonly (string Text, bool IsPreRelease) Compiled =
        Read(typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion);

    /// <param name="compiled">"1.5.0-rc.1+e9358b9": depois do "+" vem o commit de onde o programa saiu.</param>
    internal static (string Text, bool IsPreRelease) Read(string compiled)
    {
        var text = compiled.Split('+')[0];
        return (text, text.Contains('-'));
    }

    internal static Version ThreeParts(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));
}
