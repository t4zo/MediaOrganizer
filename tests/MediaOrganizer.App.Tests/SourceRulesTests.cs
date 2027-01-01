using System.Text.RegularExpressions;
using MediaOrganizer.App.Tests.Support;
using MediaOrganizer.Core;

namespace MediaOrganizer.App.Tests;

/// <summary>Regras do visual que o compilador não garante.</summary>
public sealed partial class SourceRulesTests
{
    [Fact]
    public void ViewsUseOnlyTokens() =>
        Assert.Empty(Lines("Views", "*.axaml").Where(l => HexColor().IsMatch(l.Text)).Select(l => l.Place));

    [Fact]
    public void BlurOnlyInGlassPanel() =>
        Assert.Empty(Lines("", "*.*")
            .Where(l => l.Text.Contains("BackdropEffect", StringComparison.Ordinal) && !l.Place.StartsWith("Controls/GlassPanel.", StringComparison.Ordinal))
            .Select(l => l.Place));

    /// <summary>O número se repete nos scripts. Errado, o aviso de versão nova apareceria para todo mundo.</summary>
    [Fact]
    public void VersionIsTheSameEverywhere()
    {
        Assert.Contains($"VERSION:-{AppVersion.Text}}}", File.ReadAllText(RepoRoot.Combine("build.sh")), StringComparison.Ordinal);
        Assert.Contains($"$Version = '{AppVersion.Text}'", File.ReadAllText(RepoRoot.Combine("build.ps1")), StringComparison.Ordinal);
    }

    private static IEnumerable<(string Place, string Text)> Lines(string directory, string pattern)
    {
        var app = RepoRoot.Combine("src", "MediaOrganizer.App");
        return from file in Directory.EnumerateFiles(Path.Combine(app, directory), pattern, SearchOption.AllDirectories)
               let name = Path.GetRelativePath(app, file).Replace('\\', '/')
               where !name.StartsWith("bin/", StringComparison.Ordinal) && !name.StartsWith("obj/", StringComparison.Ordinal)
               where name.EndsWith(".axaml", StringComparison.Ordinal) || name.EndsWith(".cs", StringComparison.Ordinal)
               from line in File.ReadLines(file).Select((text, index) => (text, index))
               select ($"{name}:{line.index + 1}", line.text);
    }

    [GeneratedRegex("#(?:[0-9A-Fa-f]{8}|[0-9A-Fa-f]{6})\\b")]
    private static partial Regex HexColor();
}
