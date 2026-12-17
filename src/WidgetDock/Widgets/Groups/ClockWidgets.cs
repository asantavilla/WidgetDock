using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WidgetDock.Theme;

namespace WidgetDock.Widgets.Groups;

/// <summary>Time, with dimmed seconds and the date underneath.</summary>
public sealed class ClockWidget : Widget
{
    private TextBlock _time = null!, _seconds = null!, _date = null!;

    protected override TickRate Rate => TickRate.Fast;

    protected override UIElement Build()
    {
        _time = Label("00:00", 15, ThemeManager.Foreground, FontWeights.SemiBold);
        _seconds = Label(":00", 10, ThemeManager.ForegroundFaint, FontWeights.SemiBold);
        _seconds.VerticalAlignment = VerticalAlignment.Bottom;
        _seconds.Margin = new Thickness(1, 0, 0, 2);
        _date = Label("", UI.CaptionSize, ThemeManager.ForegroundFaint);
        _date.HorizontalAlignment = HorizontalAlignment.Center;

        var top = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        top.Children.Add(_time);
        top.Children.Add(_seconds);

        return Column(top, _date);
    }

    protected override void Refresh()
    {
        var now = DateTime.Now;
        bool h24 = Context.Settings.TwentyFourHourClock;

        _time.Text = now.ToString(h24 ? "HH:mm" : "h:mm", CultureInfo.CurrentCulture);
        _seconds.Text = Context.Settings.ShowSeconds ? now.ToString(":ss") : (h24 ? "" : now.ToString(" tt"));
        _seconds.Visibility = _seconds.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _date.Text = now.ToString("ddd d MMM", CultureInfo.CurrentCulture);
    }
}

/// <summary>Just the date, for people who keep the clock elsewhere.</summary>
public sealed class DateWidget : Widget
{
    private TextBlock _day = null!, _rest = null!;

    protected override TickRate Rate => TickRate.Slow;

    protected override UIElement Build()
    {
        _day = Label("", UI.BigSize, ThemeManager.Foreground, FontWeights.SemiBold);
        _day.HorizontalAlignment = HorizontalAlignment.Center;
        _rest = Label("", UI.CaptionSize, ThemeManager.ForegroundFaint);
        _rest.HorizontalAlignment = HorizontalAlignment.Center;
        return Column(_day, _rest);
    }

    protected override void Refresh()
    {
        var now = DateTime.Now;
        _day.Text = now.Day.ToString(CultureInfo.CurrentCulture);
        _rest.Text = now.ToString("ddd MMM", CultureInfo.CurrentCulture).ToUpperInvariant();
    }
}

/// <summary>Split-flap digits, each on its own tile.</summary>
public sealed class FlipClockWidget : Widget
{
    private readonly List<Border> _tiles = new();
    private readonly List<TextBlock> _digits = new();
    private TextBlock _suffix = null!;

    protected override TickRate Rate => TickRate.Fast;

    protected override UIElement Build()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        for (int i = 0; i < 4; i++)
        {
            var digit = Label("0", 16, ThemeManager.Foreground, FontWeights.Bold);
            digit.HorizontalAlignment = HorizontalAlignment.Center;

            var tile = new Border
            {
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4, 0, 4, 0),
                MinWidth = 17,
                Margin = new Thickness(i == 0 ? 0 : 2, 0, 0, 0),
                Child = digit
            };
            tile.SetResourceReference(Border.BackgroundProperty, ThemeManager.HoverBackground);

            _tiles.Add(tile);
            _digits.Add(digit);
            row.Children.Add(tile);
        }

        _suffix = Label("", UI.CaptionSize, ThemeManager.ForegroundFaint);
        _suffix.Margin = new Thickness(4, 0, 0, 0);
        _suffix.VerticalAlignment = VerticalAlignment.Bottom;
        row.Children.Add(_suffix);

        return row;
    }

    protected override void Refresh()
    {
        var now = DateTime.Now;
        bool h24 = Context.Settings.TwentyFourHourClock;
        string text = now.ToString(h24 ? "HHmm" : "hhmm", CultureInfo.CurrentCulture);

        for (int i = 0; i < 4 && i < text.Length; i++) _digits[i].Text = text[i].ToString();

        _suffix.Text = h24 ? "" : now.ToString("tt", CultureInfo.CurrentCulture);
        _suffix.Visibility = h24 ? Visibility.Collapsed : Visibility.Visible;
    }
}

/// <summary>A round clock face with three hands.</summary>
public sealed class AnalogClockWidget : Widget
{
    private AnalogFace _face = null!;

    protected override TickRate Rate => TickRate.Fast;

    protected override UIElement Build() => _face = new AnalogFace();

    protected override void Refresh() => _face.Time = DateTime.Now;

    private sealed class AnalogFace : FrameworkElement
    {
        private DateTime _time = DateTime.Now;

        public AnalogFace() => Width = Height = 34;

        public DateTime Time
        {
            get => _time;
            set { _time = value; InvalidateVisual(); }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            var centre = new Point(ActualWidth / 2, ActualHeight / 2);
            double radius = size / 2 - 1.5;

            var rim = new Pen(ThemeManager.Brush(ThemeManager.ForegroundFaint), 1.2);
            dc.DrawEllipse(null, rim, centre, radius, radius);

            Brush hands = ThemeManager.Brush(ThemeManager.Foreground);
            Brush second = ThemeManager.Brush(ThemeManager.Accent);

            double hourAngle = (_time.Hour % 12 + _time.Minute / 60.0) * 30;
            double minuteAngle = (_time.Minute + _time.Second / 60.0) * 6;
            double secondAngle = _time.Second * 6;

            DrawHand(dc, centre, radius * 0.52, hourAngle, new Pen(hands, 2.0));
            DrawHand(dc, centre, radius * 0.76, minuteAngle, new Pen(hands, 1.5));
            DrawHand(dc, centre, radius * 0.84, secondAngle, new Pen(second, 1.0));

            dc.DrawEllipse(second, null, centre, 1.4, 1.4);
        }

        private static void DrawHand(DrawingContext dc, Point centre, double length, double degrees, Pen pen)
        {
            pen.StartLineCap = pen.EndLineCap = PenLineCap.Round;
            double rad = (degrees - 90) * Math.PI / 180;
            dc.DrawLine(pen, centre,
                new Point(centre.X + length * Math.Cos(rad), centre.Y + length * Math.Sin(rad)));
        }
    }
}

/// <summary>Several cities side by side.</summary>
public sealed class WorldClockWidget : Widget
{
    private readonly List<(TextBlock city, TextBlock time, TimeZoneInfo? zone)> _entries = new();

    protected override TickRate Rate => TickRate.Fast;

    protected override UIElement Build()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        foreach (string id in Context.Settings.WorldClocks.Take(4))
        {
            TimeZoneInfo? zone = null;
            try { zone = TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                AppPaths.Log($"Unknown time zone '{id}'.");
            }

            var city = Label(ShortName(zone?.Id ?? id), UI.CaptionSize, ThemeManager.ForegroundFaint);
            var time = Label("--:--", UI.BodySize, ThemeManager.Foreground, FontWeights.SemiBold);
            city.HorizontalAlignment = time.HorizontalAlignment = HorizontalAlignment.Center;

            var column = Column(city, time);
            column.Margin = new Thickness(_entries.Count == 0 ? 0 : 10, 0, 0, 0);
            row.Children.Add(column);

            _entries.Add((city, time, zone));
        }

        if (_entries.Count == 0)
            row.Children.Add(Label("No clocks set", UI.CaptionSize, ThemeManager.ForegroundFaint));

        return row;
    }

    protected override void Refresh()
    {
        string format = Context.Settings.TwentyFourHourClock ? "HH:mm" : "h:mm tt";

        foreach (var (_, time, zone) in _entries)
        {
            time.Text = zone is null
                ? "--:--"
                : TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).ToString(format, CultureInfo.CurrentCulture);
        }
    }

    /// <summary>"Eastern Standard Time" reads better as "Eastern".</summary>
    private static string ShortName(string id)
    {
        string trimmed = id.Replace(" Standard Time", "").Replace(" Daylight Time", "");
        int slash = trimmed.LastIndexOf('/');
        if (slash >= 0) trimmed = trimmed[(slash + 1)..].Replace('_', ' ');
        return trimmed.ToUpperInvariant();
    }
}
