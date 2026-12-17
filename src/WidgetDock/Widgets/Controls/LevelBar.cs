using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WidgetDock.Widgets.Controls;

/// <summary>A rounded fill bar: volume, battery, progress, any 0-1 value.</summary>
public sealed class LevelBar : Border
{
    private readonly Border _fill;
    private double _value;

    public LevelBar(double width, double height, Brush fillBrush, Brush trackBrush)
    {
        Width = width;
        Height = height;
        CornerRadius = new CornerRadius(height / 2);
        Background = trackBrush;
        VerticalAlignment = VerticalAlignment.Center;
        ClipToBounds = true;

        _fill = new Border
        {
            Background = fillBrush,
            CornerRadius = new CornerRadius(height / 2),
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = 0
        };

        Child = _fill;
    }

    /// <summary>0 to 1.</summary>
    public double Value
    {
        get => _value;
        set
        {
            _value = Math.Clamp(value, 0, 1);
            _fill.Width = Math.Max(_value > 0 ? Height : 0, Width * _value);
        }
    }

    public Brush FillBrush
    {
        get => _fill.Background;
        set => _fill.Background = value;
    }
}

/// <summary>A row of bars, as used for hour-by-hour screen time.</summary>
public sealed class BarChart : StackPanel
{
    private readonly List<Border> _bars = new();
    private readonly double _height;

    public BarChart(int count, double barWidth, double gap, double height, Brush brush)
    {
        Orientation = Orientation.Horizontal;
        VerticalAlignment = VerticalAlignment.Bottom;
        Height = _height = height;

        for (int i = 0; i < count; i++)
        {
            var bar = new Border
            {
                Width = barWidth,
                Height = 1,
                CornerRadius = new CornerRadius(barWidth / 2),
                Background = brush,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(i == 0 ? 0 : gap, 0, 0, 0)
            };
            _bars.Add(bar);
            Children.Add(bar);
        }
    }

    public void SetValues(IReadOnlyList<double> values)
    {
        double max = values.Count == 0 ? 0 : values.Max();
        if (max <= 0) max = 1;

        for (int i = 0; i < _bars.Count; i++)
        {
            double v = i < values.Count ? values[i] : 0;
            _bars[i].Height = Math.Max(1, v / max * _height);
            _bars[i].Opacity = v <= 0 ? 0.25 : 1;
        }
    }
}
