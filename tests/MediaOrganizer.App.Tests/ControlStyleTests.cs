using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using MediaOrganizer.App.Tests.Support;

namespace MediaOrganizer.App.Tests;

public sealed class ControlStyleTests
{
    [Theory]
    [InlineData("botão")]
    [InlineData("seletor")]
    [InlineData("chave")]
    [InlineData("lista")]
    public Task KeyboardFocusHasAnOutline(string kind) => Ui.Run(() =>
    {
        Control control = kind switch
        {
            "botão" => new Button { Content = "Analisar" },
            "seletor" => new TabStrip { Classes = { "segmented" }, Items = { new TabStripItem { Content = "Séries" } } },
            "chave" => new ToggleSwitch(),
            _ => new ListBox { Items = { new ListBoxItem { Content = "Dark" } }, Width = 200 },
        };
        control.Margin = new Thickness(20);
        control.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        var window = Show(new StackPanel { Children = { control } });
        var focusable = control is ItemsControl items ? items.ContainerFromIndex(0)! : control;
        var area = new Rect(focusable.TranslatePoint(default, window)!.Value, focusable.Bounds.Size);

        Assert.Equal(0, Pixels.Of(window).Count(area, Token("AccentTextBrush")));
        Assert.True(focusable.Focus(NavigationMethod.Tab));

        Assert.True(Pixels.Of(window).Count(area, Token("AccentTextBrush")) > area.Width);
        window.Close();
    });

    [Fact]
    public Task SelectedRowUsesOnlyTheMainTextColor() => Ui.Run(() =>
    {
        var list = new ListBox
        {
            ItemsSource = (string[])["Dark", "Chernobyl"],
            ItemTemplate = new FuncDataTemplate<string>((name, _) => new TextBlock { Text = name, Classes = { "status", "problem" } }),
            SelectedIndex = 0,
        };
        var window = Show(list);
        var texts = list.GetVisualDescendants().OfType<TextBlock>().ToDictionary(t => t.Text!, t => ((ISolidColorBrush)t.Foreground!).Color);

        Assert.Equal(Token("TextBrush"), texts["Dark"]);
        Assert.Equal(Token("DangerBrush"), texts["Chernobyl"]);
        window.Close();
    });

    [Fact]
    public Task SelectedTextIsReadable() => Ui.Run(() =>
    {
        var (box, block) = (new TextBox { Text = "Dark" }, new SelectableTextBlock { Text = "Dark" });
        var window = Show(new StackPanel { Children = { box, block } });

        Assert.All(new[] { (box.SelectionForegroundBrush, box.SelectionBrush), (block.SelectionForegroundBrush, block.SelectionBrush) }, c =>
            Assert.True(Wcag.Contrast(((ISolidColorBrush)c.Item1!).Color, ((ISolidColorBrush)c.Item2!).Color) >= Wcag.MinimumForText));
        window.Close();
    });

    /// <summary>No vidro, um botão desligado só fica apagado: um fundo próprio pareceria outra peça.</summary>
    [Fact]
    public Task DisabledButtonOnGlassKeepsTheGlass() => Ui.Run(() =>
    {
        var button = new Button { Content = "Cancelar", Classes = { "subtle" }, IsEnabled = false };
        var window = Show(new Controls.GlassPanel { Content = button });

        var background = button.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First().Background;

        Assert.Equal(0, (background as ISolidColorBrush)?.Color.A ?? 0);
        window.Close();
    });

    private static Window Show(Control content)
    {
        Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        var window = new Window { Content = content, Width = 400, Height = 200 };
        window.Show();
        AppHarness.Pump();
        return window;
    }

    private static Color Token(string key) => Assert.IsType<ISolidColorBrush>(
        Application.Current!.TryGetResource(key, Avalonia.Styling.ThemeVariant.Light, out var value) ? value : null, exactMatch: false).Color;
}
