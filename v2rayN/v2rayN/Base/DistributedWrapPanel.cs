using System.Windows;
using System.Windows.Controls;

namespace v2rayN.Base;

public class DistributedWrapPanel : Panel
{
    public static readonly DependencyProperty ItemSpacingProperty = DependencyProperty.Register(
        nameof(ItemSpacing),
        typeof(double),
        typeof(DistributedWrapPanel),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty LineSpacingProperty = DependencyProperty.Register(
        nameof(LineSpacing),
        typeof(double),
        typeof(DistributedWrapPanel),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double ItemSpacing
    {
        get => (double)GetValue(ItemSpacingProperty);
        set => SetValue(ItemSpacingProperty, value);
    }

    public double LineSpacing
    {
        get => (double)GetValue(LineSpacingProperty);
        set => SetValue(LineSpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var lines = Lines(availableSize.Width, child =>
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
            return child.DesiredSize;
        });
        return new Size(
            lines.Count == 0 ? 0 : Math.Min(lines.Max(line => line.Width), availableSize.Width),
            lines.Sum(line => line.Height) + (LineSpacing * Math.Max(0, lines.Count - 1)));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var lines = Lines(finalSize.Width, child => child.DesiredSize);
        var top = 0.0;
        foreach (var line in lines)
        {
            var left = 0.0;
            var gap = ItemSpacing;
            if (lines.Count == 1 && line.Children.Count > 1)
            {
                var total = line.Width + (ItemSpacing * (line.Children.Count - 1));
                var extra = finalSize.Width - total;
                if (extra > 0)
                {
                    gap = Math.Min(ItemSpacing + (extra / (line.Children.Count - 1)), ItemSpacing * 3);
                }
            }
            foreach (var child in line.Children)
            {
                child.Arrange(new Rect(left, top, child.DesiredSize.Width, line.Height));
                left += child.DesiredSize.Width + gap;
            }
            top += line.Height + LineSpacing;
        }
        return finalSize;
    }

    private List<Line> Lines(double width, Func<UIElement, Size> size)
    {
        var lines = new List<Line>();
        Line? line = null;
        foreach (UIElement child in InternalChildren)
        {
            var childSize = size(child);
            if (line is null || (line.Children.Count > 0 && line.Width + (line.Children.Count > 0 ? ItemSpacing : 0) + childSize.Width > width))
            {
                line = new Line();
                lines.Add(line);
            }
            if (line.Children.Count > 0)
            {
                line.Width += ItemSpacing;
            }
            line.Children.Add(child);
            line.Width += childSize.Width;
            line.Height = Math.Max(line.Height, childSize.Height);
        }
        return lines;
    }

    private sealed class Line
    {
        public List<UIElement> Children { get; } = [];
        public double Width { get; set; }
        public double Height { get; set; }
    }
}
