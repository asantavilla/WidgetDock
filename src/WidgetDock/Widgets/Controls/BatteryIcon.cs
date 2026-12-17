using System.Windows;
using System.Windows.Media;

namespace WidgetDock.Widgets.Controls;

/// <summary>
/// A battery drawn rather than typed: an outlined body with a terminal nub and
/// a fill that follows the charge. Drawing it means the fill is exact at any
/// percentage, which a glyph font cannot do.
/// </summary>
public sealed class BatteryIcon : FrameworkElement
{
    private double _level;
    private bool _charging;

    public Brush Outline { get; set; } = Brushes.White;
    public Brush Fill { get; set; } = Brushes.White;
    public Brush BoltBrush { get; set; } = Brushes.Black;
    public double StrokeThickness { get; set; } = 1.4;

    public BatteryIcon(double width = 26, double height = 13)
    {
        Width = width;
        Height = height;
        VerticalAlignment = VerticalAlignment.Center;
        SnapsToDevicePixels = true;
    }

    /// <summary>0 to 1.</summary>
    public double Level
    {
        get => _level;
        set { _level = Math.Clamp(value, 0, 1); InvalidateVisual(); }
    }

    public bool Charging
    {
        get => _charging;
        set { _charging = value; InvalidateVisual(); }
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        double half = StrokeThickness / 2;
        double nubWidth = Math.Max(1.6, w * 0.075);
        double nubGap = 1.2;
        double bodyWidth = w - nubWidth - nubGap;

        var body = new Rect(half, half, Math.Max(1, bodyWidth - StrokeThickness), Math.Max(1, h - StrokeThickness));
        double radius = Math.Min(3.5, h / 3);

        var pen = new Pen(Outline, StrokeThickness);
        dc.DrawRoundedRectangle(null, pen, body, radius, radius);

        // Terminal on the right, like every battery symbol since the 1950s.
        double nubHeight = h * 0.40;
        var nub = new Rect(bodyWidth + nubGap, (h - nubHeight) / 2, nubWidth, nubHeight);
        dc.DrawRoundedRectangle(Outline, null, nub, nubWidth / 2.5, nubWidth / 2.5);

        // The charge itself, inset so it never touches the outline.
        double inset = StrokeThickness + 1.1;
        double trackWidth = body.Width - (inset - half) * 2;
        double fillWidth = trackWidth * _level;

        if (fillWidth > 0.5)
        {
            var fill = new Rect(inset, inset, fillWidth, Math.Max(1, h - inset * 2));
            double fillRadius = Math.Min(2, fill.Height / 2.5);
            dc.DrawRoundedRectangle(Fill, null, fill, fillRadius, fillRadius);
        }

        if (_charging) DrawBolt(dc, w, h, bodyWidth);
    }

    /// <summary>A small lightning mark centred on the body while plugged in.</summary>
    private void DrawBolt(DrawingContext dc, double w, double h, double bodyWidth)
    {
        double cx = bodyWidth / 2;
        double cy = h / 2;
        double s = h * 0.34;

        var bolt = new StreamGeometry();
        using (var ctx = bolt.Open())
        {
            ctx.BeginFigure(new Point(cx + s * 0.35, cy - s), true, true);
            ctx.LineTo(new Point(cx - s * 0.55, cy + s * 0.12), true, false);
            ctx.LineTo(new Point(cx + s * 0.02, cy + s * 0.12), true, false);
            ctx.LineTo(new Point(cx - s * 0.35, cy + s), true, false);
            ctx.LineTo(new Point(cx + s * 0.6, cy - s * 0.15), true, false);
            ctx.LineTo(new Point(cx - s * 0.02, cy - s * 0.15), true, false);
        }
        bolt.Freeze();

        // Outline the bolt in the fill colour so it stays visible on an empty battery.
        dc.DrawGeometry(BoltBrush, new Pen(Fill, 0.8), bolt);
    }
}
