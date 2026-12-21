using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Nectar.Public.Views.Components;

/// <summary>
/// A flat progress bar drawn as two rectangles. Cards in long lists use it instead of a ProgressBar,
/// whose template brings a set of controls and animations per card.
/// </summary>
public class ProgressStrip : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<ProgressStrip, double>(nameof(Value));

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<ProgressStrip, IBrush?>(nameof(TrackBrush));

    public static readonly StyledProperty<IBrush?> FillBrushProperty =
        AvaloniaProperty.Register<ProgressStrip, IBrush?>(nameof(FillBrush));

    static ProgressStrip()
    {
        AffectsRender<ProgressStrip>(ValueProperty, TrackBrushProperty, FillBrushProperty);
    }

    /// <summary>The progress from 0 to 100.</summary>
    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public IBrush? FillBrush
    {
        get => GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        Rect bounds = new(Bounds.Size);

        if (TrackBrush is not null)
            context.FillRectangle(TrackBrush, bounds);

        double fraction = Math.Clamp(Value / 100, 0, 1);
        if (FillBrush is not null && fraction > 0)
            context.FillRectangle(FillBrush, new Rect(0, 0, bounds.Width * fraction, bounds.Height));
    }
}
