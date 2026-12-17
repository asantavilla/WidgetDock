using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace WidgetDock.Widgets.Controls;

/// <summary>
/// A progress ring with a value in the middle. Drawn directly rather than
/// composed from shapes, so a dock full of them stays cheap to render.
/// </summary>
public sealed class Ring : FrameworkElement
{
    private double _value;
    private string _text = "";
    private string _caption = "";

    public Brush TrackBrush { get; set; } = Brushes.Transparent;
    public Brush ValueBrush { get; set; } = Brushes.White;
    public Brush TextBrush { get; set; } = Brushes.White;
    public double Thickness { get; set; } = 3;
    public double FontSize { get; set; } = 11;

    public Ring(double diameter = 30)
    {
        Width = Height = diameter;
        SnapsToDevicePixels = true;
    }

    /// <summary>0 to 1.</summary>
    public double Value
    {
        get => _value;
        set { _value = Math.Clamp(value, 0, 1); InvalidateVisual(); }
    }

    public string Text
    {
        get => _text;
        set { _text = value; InvalidateVisual(); }
    }

    /// <summary>Small label under the number, e.g. "CPU".</summary>
    public string Caption
    {
        get => _caption;
        set { _caption = value; InvalidateVisual(); }
    }

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;

        var centre = new Point(ActualWidth / 2, ActualHeight / 2);
        double radius = (size - Thickness) / 2;

        var trackPen = new Pen(TrackBrush, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var valuePen = new Pen(ValueBrush, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        dc.DrawEllipse(null, trackPen, centre, radius, radius);

        if (_value > 0.001)
        {
            double sweep = 360 * _value;
            var start = PointOnCircle(centre, radius, -90);
            var end = PointOnCircle(centre, radius, -90 + sweep);

            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(start, false, false);
                ctx.ArcTo(end, new Size(radius, radius), 0, sweep > 180,
                    SweepDirection.Clockwise, true, false);
            }
            geometry.Freeze();
            dc.DrawGeometry(null, valuePen, geometry);
        }

        if (string.IsNullOrEmpty(_text)) return;

        var main = Text2(_text, FontSize, TextBrush, FontWeights.SemiBold);
        bool hasCaption = !string.IsNullOrEmpty(_caption);

        if (hasCaption)
        {
            var caption = Text2(_caption, FontSize * 0.62, TextBrush, FontWeights.Normal);
            double totalHeight = main.Height + caption.Height - 2;
            dc.DrawText(main, new Point(centre.X - main.Width / 2, centre.Y - totalHeight / 2));
            dc.DrawText(caption, new Point(centre.X - caption.Width / 2, centre.Y - totalHeight / 2 + main.Height - 2));
        }
        else
        {
            dc.DrawText(main, new Point(centre.X - main.Width / 2, centre.Y - main.Height / 2));
        }
    }

    private static Point PointOnCircle(Point centre, double radius, double degrees)
    {
        double rad = degrees * Math.PI / 180;
        return new Point(centre.X + radius * Math.Cos(rad), centre.Y + radius * Math.Sin(rad));
    }

    private FormattedText Text2(string text, double size, Brush brush, FontWeight weight) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(UI.Font, FontStyles.Normal, weight, FontStretches.Normal),
            size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
