using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MediaOrganizer.App.Tests.Support;

namespace MediaOrganizer.App.Tests;

public sealed class TokenTests
{
    private static readonly string[] Surfaces = ["AppBackgroundBrush", "CardBrush"];
    private static readonly string[] Texts = ["TextBrush", "MutedTextBrush", "AccentTextBrush", "WarningBrush", "SuccessBrush", "DangerBrush"];
    private static readonly string[] Themes = ["Light", "Dark"];

    // Superfície: o primeiro token é opaco; os seguintes, translúcidos, vão por cima dele.
    private static readonly (string Surface, string Text)[] Pairs =
    [
        .. from surface in Surfaces from text in Texts select (surface, text),
        ("CardBrush+ListSelectionBrush", "TextBrush"),
        ("AppBackgroundBrush+FillBrush", "TextBrush"),
        ("CardBrush+FillBrush", "MutedTextBrush"),
        ("AccentBrush", "White"),
        ("DangerBrush", "OnDangerBrush"),
    ];

    public static IEnumerable<TheoryDataRow<string, string, string>> Cases =>
        from theme in Themes
        from pair in Pairs
        select new TheoryDataRow<string, string, string>(theme, pair.Surface, pair.Text);

    [Theory]
    [MemberData(nameof(Cases))]
    public Task TextIsReadable(string theme, string surface, string text) => Ui.Run(() =>
    {
        var background = surface.Split('+').Select(key => Token(theme, key)).Aggregate((bottom, top) => Wcag.Over(top, bottom));

        var contrast = Wcag.Contrast(Token(theme, text), background);

        Assert.True(contrast >= Wcag.MinimumForText, $"{text} sobre {surface} ({theme}): {contrast:0.00}");
    });

    [Fact]
    public Task PlaceholderIsNotFaded() => Ui.Run(() =>
    {
        var box = new TextBox { PlaceholderText = "Filtrar por nome..." };
        var window = new Window { Content = box, Width = 300, Height = 100 };
        window.Show();
        AppHarness.Pump();

        var placeholder = box.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PART_Placeholder");

        Assert.Equal(1, placeholder.Opacity);
        Assert.Equal(Token("Light", "MutedTextBrush"), Assert.IsType<ISolidColorBrush>(placeholder.Foreground, exactMatch: false).Color);
        window.Close();
    });

    private static Color Token(string theme, string key)
    {
        if (key == "White") return Colors.White;
        var variant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        Assert.True(Application.Current!.TryGetResource(key, variant, out var value), $"Falta o token {key}.");
        return Assert.IsType<ISolidColorBrush>(value, exactMatch: false).Color;
    }
}
