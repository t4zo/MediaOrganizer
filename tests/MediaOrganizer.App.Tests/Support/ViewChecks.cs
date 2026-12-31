using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace MediaOrganizer.App.Tests.Support;

/// <summary>Conferências que valem para qualquer tela.</summary>
internal static class ViewChecks
{
    /// <summary>Comandos que a pessoa consegue acionar: botões visíveis, itens de menu, atalhos e gestos.</summary>
    public static IReadOnlyCollection<ICommand> Commands(Visual root)
    {
        var found = new HashSet<ICommand>();
        foreach (var visual in root.GetSelfAndVisualDescendants().ToList())
        {
            if (visual is InputElement input)
                found.UnionWith(input.KeyBindings.Select(k => k.Command).OfType<ICommand>());
            if (visual is not Button button) continue;
            if (button.Command is { } command && (button.IsEffectivelyVisible || button.HotKey is not null)) found.Add(command);
            if (button.IsEffectivelyVisible && button.Flyout is { } flyout) found.UnionWith(InFlyout(button, flyout));
        }
        return found;
    }

    private static List<ICommand> InFlyout(Button button, FlyoutBase flyout)
    {
        flyout.ShowAt(button); // os vínculos dos itens só valem com o menu aberto
        AppHarness.Pump();
        var commands = flyout switch
        {
            MenuFlyout menu => menu.Items.OfType<MenuItem>().Select(i => i.Command).OfType<ICommand>().ToList(),
            Flyout { Content: Visual content } => [.. Commands(content)],
            _ => [],
        };
        flyout.Hide();
        AppHarness.Pump();
        return commands;
    }

    /// <summary>Botões só com ícone que não dizem o que fazem: precisam de dica e de nome acessível.</summary>
    public static IReadOnlyList<Control> IconButtonsWithoutName(Visual root) =>
        [.. root.GetSelfAndVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible && !IsPartOfAvaloniaControl(b))
            .Where(b => !b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text)))
            .Where(b => string.IsNullOrEmpty(AutomationProperties.GetName(b)) || b is not CheckBox && ToolTip.GetTip(b) is null)];

    private static bool IsPartOfAvaloniaControl(Control control) =>
        control.TemplatedParent is { } parent && parent.GetType().Assembly != typeof(App).Assembly;

    /// <summary>O que aparece (já recortado) dentro de uma área da janela.</summary>
    public static IReadOnlyList<Control> Inside(Rect area, Visual root) =>
        [.. root.GetSelfAndVisualDescendants().OfType<Control>()
            .Where(c => c is Image or Button or TextBox || c is TextBlock { Text.Length: > 0 })
            .Where(c => c.IsEffectivelyVisible && VisibleBounds(c) is { Width: > 0.5, Height: > 0.5 } bounds && Overlap(bounds, area))];

    /// <summary>Textos com contraste abaixo do mínimo sobre o que está de fato desenhado atrás deles (o véu, o vidro).</summary>
    public static IReadOnlyList<string> Unreadable(TopLevel window, IEnumerable<TextBlock> texts)
    {
        var pixels = Pixels.Of(window);
        var found = new List<string>();
        foreach (var text in texts)
        {
            // Logo acima do texto está o fundo dele.
            var place = Bounds(text, window);
            var background = pixels[place.X + Math.Min(4, place.Width / 2), place.Y - 1];
            var color = Assert.IsType<ISolidColorBrush>(text.Foreground, exactMatch: false).Color;
            if (Wcag.Contrast(Wcag.Over(color, background), background) < Wcag.MinimumForText) found.Add($"\"{text.Text}\": {color} sobre {background}");
        }
        return found;
    }

    /// <summary>Área visível do controle, em coordenadas da janela.</summary>
    public static Rect VisibleBounds(Visual visual)
    {
        var top = TopLevel.GetTopLevel(visual)!;
        var bounds = Bounds(visual, top);
        foreach (var parent in visual.GetVisualAncestors().Where(a => a.ClipToBounds))
            bounds = bounds.Intersect(Bounds(parent, top));
        return bounds;
    }

    private static Rect Bounds(Visual visual, TopLevel top) =>
        visual.TransformToVisual(top) is { } matrix ? new Rect(visual.Bounds.Size).TransformToAABB(matrix) : default;

    private static bool Overlap(Rect a, Rect b) => a.Intersect(b) is { Width: > 0.5, Height: > 0.5 };
}
