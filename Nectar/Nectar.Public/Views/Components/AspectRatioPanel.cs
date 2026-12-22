using Avalonia;
using Avalonia.Controls;

namespace Nectar.Public.Views.Components;

/// <summary>
/// A panel whose height follows its width, so artwork with a fixed shape is shown whole instead of cropped.
/// </summary>
public sealed class AspectRatioPanel : Panel
{
    public static readonly StyledProperty<double> RatioProperty =
        AvaloniaProperty.Register<AspectRatioPanel, double>(nameof(Ratio), 460d / 215d);

    static AspectRatioPanel()
    {
        AffectsMeasure<AspectRatioPanel>(RatioProperty);
    }

    /// <summary>Width divided by height. The default is the shape of a Steam header image.</summary>
    public double Ratio
    {
        get => GetValue(RatioProperty);
        set => SetValue(RatioProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        Size size = new(width, width / Ratio);

        foreach (Control child in Children)
            child.Measure(size);

        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Size size = new(finalSize.Width, finalSize.Width / Ratio);

        foreach (Control child in Children)
            child.Arrange(new Rect(size));

        return size;
    }
}
