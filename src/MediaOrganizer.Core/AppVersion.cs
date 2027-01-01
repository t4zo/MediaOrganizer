namespace MediaOrganizer.Core;

/// <summary>A versão do app, lida do programa compilado. Ela é definida em <c>Directory.Build.props</c>.</summary>
public static class AppVersion
{
    /// <summary>Sempre três partes: o programa traz 1.5.0.0, e para o .NET isso é maior que 1.5.0.</summary>
    public static Version Current { get; } = ThreeParts(typeof(AppVersion).Assembly.GetName().Version!);

    /// <summary>"1.5.0"</summary>
    public static string Text { get; } = Current.ToString();

    internal static Version ThreeParts(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));
}
