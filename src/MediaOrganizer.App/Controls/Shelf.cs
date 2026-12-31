using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;

namespace MediaOrganizer.App.Controls;

/// <summary>
/// Prateleira de cartões que rola para o lado. Os cartões somem aos poucos antes de chegar ao menu, e com o mouse em cima
/// aparecem botões nas pontas em que há o que ver.
/// </summary>
[PseudoClasses(":canprevious", ":cannext")]
[TemplatePart("PART_ScrollViewer", typeof(ScrollViewer))]
[TemplatePart("PART_Previous", typeof(Button))]
[TemplatePart("PART_Next", typeof(Button))]
public sealed class Shelf : PosterList
{
    private ScrollViewer? _scroller;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _scroller = e.NameScope.Get<ScrollViewer>("PART_ScrollViewer");
        _scroller.ScrollChanged += (_, _) => UpdateButtons();
        e.NameScope.Get<Button>("PART_Previous").Click += (_, _) => Turn(-1);
        e.NameScope.Get<Button>("PART_Next").Click += (_, _) => Turn(1);
    }

    protected override void Reveal(Control card)
    {
        base.Reveal(card);
        this.BringIntoView(); // e a página até a prateleira
    }

    private void UpdateButtons()
    {
        PseudoClasses.Set(":canprevious", _scroller!.Offset.X > 1);
        PseudoClasses.Set(":cannext", _scroller.Offset.X < _scroller.Extent.Width - _scroller.Viewport.Width - 1);
    }

    /// <summary>Anda quantos cartões inteiros couberem, e para com um deles alinhado ao título.</summary>
    private void Turn(int direction)
    {
        if (GetRealizedContainers().FirstOrDefault() is not { } card) return;
        var step = card.Bounds.Width + card.Margin.Left + card.Margin.Right;
        var cards = Math.Max(1, Math.Floor(_scroller!.Viewport.Width / step));
        _scroller.Offset = new Vector((Math.Round(_scroller.Offset.X / step) + direction * cards) * step, 0);
    }
}
