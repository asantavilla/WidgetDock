using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WidgetDock.Services;
using WidgetDock.Theme;
using WidgetDock.Widgets.Controls;

namespace WidgetDock.Widgets.Groups;

/// <summary>Processor load as a ring.</summary>
public sealed class CpuRingWidget : Widget
{
    private Ring _ring = null!;

    protected override UIElement Build() =>
        _ring = new Ring(30) { Caption = "CPU", FontSize = 10.5 };

    protected override void Refresh()
    {
        _ring.TrackBrush = ThemeManager.Brush(ThemeManager.ForegroundFaint);
        _ring.ValueBrush = ThemeManager.Brush(ThemeManager.Accent);
        _ring.TextBrush = ThemeManager.Brush(ThemeManager.Foreground);
        _ring.Value = Context.Stats.CpuPercent / 100;
        _ring.Text = $"{Context.Stats.CpuPercent:0}";
    }
}

/// <summary>Memory in use as a ring.</summary>
public sealed class RamRingWidget : Widget
{
    private Ring _ring = null!;

    protected override UIElement Build() =>
        _ring = new Ring(30) { Caption = "RAM", FontSize = 10.5 };

    protected override void Refresh()
    {
        _ring.TrackBrush = ThemeManager.Brush(ThemeManager.ForegroundFaint);
        _ring.ValueBrush = ThemeManager.Brush(ThemeManager.Accent);
        _ring.TextBrush = ThemeManager.Brush(ThemeManager.Foreground);
        _ring.Value = Context.Stats.RamPercent / 100;
        _ring.Text = $"{Context.Stats.RamPercent:0}";
    }
}

/// <summary>CPU and memory load as two labelled bars.</summary>
public sealed class CpuRamWidget : Widget
{
    private LevelBar _cpuBar = null!, _ramBar = null!;
    private TextBlock _cpuText = null!, _ramText = null!;

    protected override UIElement Build()
    {
        _cpuBar = NewBar();
        _ramBar = NewBar();
        _cpuText = Value("0%");
        _ramText = Value("0%");

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition());

        AddRow(grid, 0, "CPU", _cpuBar, _cpuText);
        AddRow(grid, 1, "RAM", _ramBar, _ramText);
        return grid;
    }

    private static void AddRow(Grid grid, int row, string name, LevelBar bar, TextBlock value)
    {
        var label = Label(name, UI.CaptionSize, ThemeManager.ForegroundFaint);
        Grid.SetRow(label, row); Grid.SetColumn(label, 0);
        Grid.SetRow(bar, row); Grid.SetColumn(bar, 2);
        Grid.SetRow(value, row); Grid.SetColumn(value, 4);
        grid.Children.Add(label);
        grid.Children.Add(bar);
        grid.Children.Add(value);
    }

    private static LevelBar NewBar() => new(38, 4,
        ThemeManager.Brush(ThemeManager.Accent),
        ThemeManager.Brush(ThemeManager.AccentMuted));

    private static TextBlock Value(string text)
    {
        var block = Label(text, UI.CaptionSize, ThemeManager.Foreground, FontWeights.SemiBold);
        block.MinWidth = 26;
        block.TextAlignment = TextAlignment.Right;
        return block;
    }

    protected override void Refresh()
    {
        _cpuBar.Value = Context.Stats.CpuPercent / 100;
        _ramBar.Value = Context.Stats.RamPercent / 100;
        _cpuText.Text = $"{Context.Stats.CpuPercent:0}%";
        _ramText.Text = $"{Context.Stats.RamPercent:0}%";
    }
}

/// <summary>Download and upload speed with a live chart.</summary>
public sealed class NetworkWidget : Widget
{
    private TextBlock _down = null!, _up = null!;
    private Sparkline _chart = null!;

    protected override UIElement Build()
    {
        _down = Label("0 KB/s", UI.CaptionSize, ThemeManager.Foreground, FontWeights.SemiBold);
        _up = Label("0 KB/s", UI.CaptionSize, ThemeManager.Foreground, FontWeights.SemiBold);

        _chart = new Sparkline(40, 52, 16)
        {
            LineBrush = ThemeManager.Brush(ThemeManager.Accent),
            FillBrush = ThemeManager.Brush(ThemeManager.AccentMuted)
        };

        var labels = Row(8,
            Row(3, Glyph("", 9, ThemeManager.ForegroundFaint), _down),
            Row(3, Glyph("", 9, ThemeManager.ForegroundFaint), _up));

        return Column(labels, _chart);
    }

    protected override void Refresh()
    {
        _down.Text = SystemStats.FormatRate(Context.Stats.DownloadBytesPerSecond);
        _up.Text = SystemStats.FormatRate(Context.Stats.UploadBytesPerSecond);
        _chart.Push(Context.Stats.DownloadBytesPerSecond + Context.Stats.UploadBytesPerSecond);
    }
}

/// <summary>
/// Charge as a solid tile whose colour follows the level: green normally, amber
/// below a quarter, red below a tenth, blue on mains power. The number sits on
/// that colour rather than beside it, so the level reads from across the room.
/// </summary>
public sealed class BatteryWidget : Widget
{
    private Border _tile = null!;
    private TextBlock _text = null!, _bolt = null!;

    protected override UIElement Build()
    {
        _bolt = new TextBlock
        {
            Text = "",
            FontFamily = UI.IconFont,
            FontSize = 10,
            VerticalAlignment = VerticalAlignment.Center
        };

        _text = new TextBlock
        {
            Text = "--",
            FontFamily = UI.Font,
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        };

        var content = Row(3, _bolt, _text);
        content.HorizontalAlignment = HorizontalAlignment.Center;

        _tile = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(9, 2, 10, 2),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF)),
            MinWidth = 46,
            VerticalAlignment = VerticalAlignment.Center,
            Child = content
        };

        return _tile;
    }

    protected override void Refresh()
    {
        var stats = Context.Stats;
        bool onBattery = stats.HasBattery && stats.BatteryPercent >= 0;

        string colourKey = !onBattery
            ? ThemeManager.Accent
            : stats.BatteryPercent switch
            {
                <= 10 => ThemeManager.Danger,
                <= 25 => ThemeManager.Warning,
                _ => ThemeManager.Positive
            };

        var background = ThemeManager.Colour(colourKey);
        _tile.Background = new SolidColorBrush(background);

        // Black or white, whichever actually reads on that colour. Amber needs
        // black; red and green need white.
        var ink = Readable(background);
        _text.Foreground = ink;
        _bolt.Foreground = ink;

        if (!onBattery)
        {
            _text.Text = "AC";
            _bolt.Text = "";          // plug
            _bolt.Visibility = Visibility.Visible;
            ToolTip = "Running on mains power";
            return;
        }

        _text.Text = stats.BatteryPercent.ToString();
        _bolt.Text = "";              // lightning
        _bolt.Visibility = stats.IsCharging ? Visibility.Visible : Visibility.Collapsed;

        ToolTip = stats.BatteryRemaining is { } left
            ? $"{stats.BatteryPercent}% - about {(int)left.TotalHours}h {left.Minutes}m left"
            : $"{stats.BatteryPercent}%{(stats.IsCharging ? " - charging" : "")}";
    }

    /// <summary>Pick the ink colour by the background's perceived brightness.</summary>
    private static Brush Readable(Color background)
    {
        double luminance = (0.299 * background.R + 0.587 * background.G + 0.114 * background.B) / 255.0;
        return luminance > 0.6 ? Brushes.Black : Brushes.White;
    }
}

/// <summary>The charge as a ring round the number.</summary>
public sealed class BatteryRingWidget : Widget
{
    private Ring _ring = null!;

    protected override UIElement Build() => _ring = new Ring(30) { FontSize = 11 };

    protected override void Refresh()
    {
        var stats = Context.Stats;
        int percent = stats.HasBattery && stats.BatteryPercent >= 0 ? stats.BatteryPercent : 100;

        _ring.TrackBrush = ThemeManager.Brush(ThemeManager.ForegroundFaint);
        _ring.TextBrush = ThemeManager.Brush(ThemeManager.Foreground);
        _ring.ValueBrush = ThemeManager.Brush(percent switch
        {
            <= 10 => ThemeManager.Danger,
            <= 25 => ThemeManager.Warning,
            _ => ThemeManager.Positive
        });

        _ring.Value = percent / 100.0;
        _ring.Text = percent.ToString();
        _ring.Caption = stats.IsCharging ? "⚡" : "";
    }
}

/// <summary>The three apps using the most CPU right now.</summary>
public sealed class TopCpuWidget : Widget
{
    private readonly List<(TextBlock name, TextBlock value)> _rows = new();

    protected override UIElement Build() => BuildProcessList(_rows, this);

    protected override void Refresh()
    {
        var top = Context.Stats.TopByCpu(3);
        for (int i = 0; i < _rows.Count; i++)
        {
            bool has = i < top.Count;
            _rows[i].name.Text = has ? top[i].Name : "";
            _rows[i].value.Text = has ? $"{top[i].CpuPercent:0.#}%" : "";
        }
    }

    internal static UIElement BuildProcessList(List<(TextBlock, TextBlock)> rows, Widget owner)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        for (int i = 0; i < 3; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition());

            var name = Label("", 9.5, ThemeManager.ForegroundMuted);
            name.MaxWidth = 92;

            var value = Label("", 9.5, ThemeManager.Foreground, FontWeights.SemiBold);
            value.TextAlignment = TextAlignment.Right;
            value.MinWidth = 34;

            Grid.SetRow(name, i); Grid.SetColumn(name, 0);
            Grid.SetRow(value, i); Grid.SetColumn(value, 2);
            grid.Children.Add(name);
            grid.Children.Add(value);
            rows.Add((name, value));
        }

        grid.Cursor = Cursors.Hand;
        grid.MouseLeftButtonUp += (_, _) => Launcher.Open("taskmgr.exe");
        owner.ToolTip = "Click to open Task Manager";
        return grid;
    }
}

/// <summary>The three apps holding the most memory.</summary>
public sealed class TopRamWidget : Widget
{
    private readonly List<(TextBlock name, TextBlock value)> _rows = new();

    protected override UIElement Build() => TopCpuWidget.BuildProcessList(_rows, this);

    protected override void Refresh()
    {
        var top = Context.Stats.TopByMemory(3);
        for (int i = 0; i < _rows.Count; i++)
        {
            bool has = i < top.Count;
            _rows[i].name.Text = has ? top[i].Name : "";
            _rows[i].value.Text = has ? SystemStats.FormatBytes(top[i].WorkingSetBytes) : "";
        }
    }
}

/// <summary>Free space on the system drive.</summary>
public sealed class DiskWidget : Widget
{
    private Ring _ring = null!;

    protected override TickRate Rate => TickRate.Slow;

    protected override UIElement Build() => _ring = new Ring(30) { Caption = "SSD", FontSize = 10.5 };

    protected override void Refresh()
    {
        var (total, free) = SystemStats.DiskSpace();
        double used = total > 0 ? (total - free) / total : 0;

        _ring.TrackBrush = ThemeManager.Brush(ThemeManager.ForegroundFaint);
        _ring.ValueBrush = ThemeManager.Brush(used > 0.9 ? ThemeManager.Warning : ThemeManager.Accent);
        _ring.TextBrush = ThemeManager.Brush(ThemeManager.Foreground);
        _ring.Value = used;
        _ring.Text = $"{used * 100:0}";
        ToolTip = total > 0 ? $"{SystemStats.FormatBytes(free)} free of {SystemStats.FormatBytes(total)}" : null;
    }
}

/// <summary>How long since the last restart.</summary>
public sealed class UptimeWidget : Widget
{
    private TextBlock _value = null!;

    protected override TickRate Rate => TickRate.Normal;

    protected override UIElement Build()
    {
        _value = Label("", UI.BodySize, ThemeManager.Foreground, FontWeights.SemiBold);
        var caption = Label("UPTIME", UI.CaptionSize, ThemeManager.ForegroundFaint);
        caption.HorizontalAlignment = _value.HorizontalAlignment = HorizontalAlignment.Center;
        return Column(caption, _value);
    }

    protected override void Refresh()
    {
        var up = Context.Stats.Uptime;
        _value.Text = up.TotalDays >= 1
            ? $"{(int)up.TotalDays}d {up.Hours}h"
            : $"{(int)up.TotalHours}h {up.Minutes}m";
    }
}

/// <summary>Shortcut buttons for the settings pages people open most.</summary>
public sealed class QuickTogglesWidget : Widget
{
    protected override UIElement Build()
    {
        var row = Row(4,
            IconButton("", "Network settings", "ms-settings:network"),
            IconButton("", "Bluetooth settings", "ms-settings:bluetooth"),
            IconButton("", "Windows settings", "ms-settings:"));
        return row;
    }

    protected override void Refresh() { }

    private static Border IconButton(string glyph, string tooltip, string uri)
    {
        var border = new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(6),
            Cursor = Cursors.Hand,
            Background = Brushes.Transparent,
            ToolTip = tooltip,
            Child = Glyph(glyph, 13, ThemeManager.Foreground)
        };

        border.MouseEnter += (_, _) => border.SetResourceReference(Border.BackgroundProperty, ThemeManager.HoverBackground);
        border.MouseLeave += (_, _) => border.Background = Brushes.Transparent;
        border.MouseLeftButtonUp += (_, _) => Launcher.Open(uri);
        return border;
    }
}
