using System.Windows;
using System.Windows.Media;

namespace WidgetDock.Widgets.Controls;

/// <summary>
/// A rolling line chart over a fixed-length history. Used for network, CPU and
/// anything else where the shape matters more than the numbers.
/// </summary>
public sealed class Sparkline : FrameworkElement
{
    private readonly double[] _values;
    private int _head;
    private int _count;

    public Brush LineBrush { get; set; } = Brushes.White;
    public Brush? FillBrush { get; set; }
    public double LineThickness { get; set; } = 1.4;

    /// <summary>Fixed ceiling for the Y axis. Null means auto-scale.</summary>
    public double? Maximum { get; set; }

    public Sparkline(int capacity = 48, double width = 56, double height = 20)
    {
        _values = new double[capacity];
        Width = width;
        Height = height;
    }

    public void Push(double value)
    {
        _values[_head] = double.IsFinite(value) ? Math.Max(0, value) : 0;
        _head = (_head + 1) % _values.Length;
        if (_count < _values.Length) _count++;
        InvalidateVisual();
    }

    public void Clear()
    {
        Array.Clear(_values);
        _head = 0;
        _count = 0;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_count < 2 || ActualWidth <= 0 || ActualHeight <= 0) return;

        double max = Maximum ?? 0;
        if (Maximum is null)
        {
            for (int i = 0; i < _count; i++) max = Math.Max(max, ValueAt(i));
            if (max <= 0) max = 1;
            max *= 1.15; // headroom so the peak is not flush with the top
        }
        if (max <= 0) max = 1;

        double stepX = ActualWidth / (_values.Length - 1);
        double inset = LineThickness / 2;
        double usable = Math.Max(1, ActualHeight - LineThickness);

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            // Oldest sample on the left, newest on the right.
            int start = _values.Length - _count;
            Point First() => Point2(start * stepX, ValueAt(0), max, usable, inset);

            ctx.BeginFigure(First(), FillBrush is not null, false);
            for (int i = 1; i < _count; i++)
                ctx.LineTo(Point2((start + i) * stepX, ValueAt(i), max, usable, inset), true, false);

            if (FillBrush is not null)
            {
                ctx.LineTo(new Point((start + _count - 1) * stepX, ActualHeight), false, false);
                ctx.LineTo(new Point(start * stepX, ActualHeight), false, false);
            }
        }
        geometry.Freeze();

        var pen = new Pen(LineBrush, LineThickness)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };

        dc.DrawGeometry(FillBrush, pen, geometry);
    }

    private static Point Point2(double x, double value, double max, double usable, double inset) =>
        new(x, inset + usable - value / max * usable);

    private double ValueAt(int index)
    {
        int offset = (_head - _count + index + _values.Length * 2) % _values.Length;
        return _values[offset];
    }
}
