using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace MediaOrganizer.App.Controls;

/// <summary>Anel de progresso: enche no sentido do relógio, a partir do topo.</summary>
public sealed class ProgressRing : Control
{
    /// <summary>De 0 a 100.</summary>
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<ProgressRing, double>(nameof(Value));

    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<ProgressRing, IBrush?>(nameof(Stroke));

    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<ProgressRing, IBrush?>(nameof(Track));

    static ProgressRing() => AffectsRender<ProgressRing>(ValueProperty, StrokeProperty, TrackProperty);

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>A volta inteira, por baixo do que já encheu.</summary>
    public IBrush? Track
    {
        get => GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    /// <summary>O traço acompanha o tamanho do anel.</summary>
    public double Thickness => Math.Min(Bounds.Width, Bounds.Height) / 8;

    public override void Render(DrawingContext context)
    {
        var radius = (Math.Min(Bounds.Width, Bounds.Height) - Thickness) / 2;
        if (radius <= 0) return;
        var center = new Rect(Bounds.Size).Center;
        context.DrawEllipse(null, new Pen(Track, Thickness), center, radius, radius);
        if (Value <= 0) return;

        var pen = new Pen(Stroke, Thickness, lineCap: PenLineCap.Round);
        if (Value >= 100)
        {
            context.DrawEllipse(null, pen, center, radius, radius);
            return;
        }
        var angle = Value / 100 * 2 * Math.PI;
        var arc = new StreamGeometry();
        using (var path = arc.Open())
        {
            path.BeginFigure(center - new Vector(0, radius), isFilled: false);
            path.ArcTo(center + new Vector(radius * Math.Sin(angle), -radius * Math.Cos(angle)), new Size(radius, radius), 0,
                isLargeArc: Value > 50, SweepDirection.Clockwise);
            path.EndFigure(isClosed: false);
        }
        context.DrawGeometry(null, pen, arc);
    }
}
