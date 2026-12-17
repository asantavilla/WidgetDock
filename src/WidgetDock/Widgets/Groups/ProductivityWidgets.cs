using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WidgetDock.Services;
using WidgetDock.Theme;
using WidgetDock.Widgets.Controls;

namespace WidgetDock.Widgets.Groups;

public sealed class TodoItem
{
    public string Text { get; set; } = "";
    public bool Done { get; set; }
}

/// <summary>Todo list on disk. Small enough that a JSON file is the right store.</summary>
public static class TodoStore
{
    private static List<TodoItem>? _cache;

    public static List<TodoItem> Items => _cache ??= Load();

    public static TodoItem? NextOpen => Items.FirstOrDefault(i => !i.Done);

    public static int OpenCount => Items.Count(i => !i.Done);

    public static void Add(string text)
    {
        Items.Add(new TodoItem { Text = text });
        Save();
    }

    public static void Save()
    {
        try { File.WriteAllText(AppPaths.TodosFile, JsonSerializer.Serialize(Items)); }
        catch (IOException ex) { AppPaths.Log($"Todo save failed: {ex.Message}"); }
    }

    private static List<TodoItem> Load()
    {
        try
        {
            if (File.Exists(AppPaths.TodosFile))
                return JsonSerializer.Deserialize<List<TodoItem>>(File.ReadAllText(AppPaths.TodosFile)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            AppPaths.Log($"Todo load failed: {ex.Message}");
        }
        return new List<TodoItem>();
    }
}

/// <summary>Your next open task with a progress ring; tick it off from the dock.</summary>
public sealed class TodosWidget : Widget
{
    private Ring _ring = null!;
    private TextBlock _text = null!;
    private Border _check = null!;

    protected override TickRate Rate => TickRate.Normal;

    protected override UIElement Build()
    {
        _ring = new Ring(22) { Thickness = 2, FontSize = 9 };

        _check = new Border
        {
            Width = 13,
            Height = 13,
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(1.3),
            Cursor = Cursors.Hand,
            Background = Brushes.Transparent
        };
        _check.SetResourceReference(Border.BorderBrushProperty, ThemeManager.ForegroundMuted);
        _check.MouseLeftButtonUp += (_, _) => CompleteNext();

        _text = Label("No tasks", UI.BodySize, ThemeManager.Foreground);
        _text.MaxWidth = 140;

        var host = Row(7, _ring, _check, _text);
        host.Cursor = Cursors.Hand;
        host.Background = Brushes.Transparent;
        host.MouseRightButtonUp += (_, e) => { e.Handled = true; PromptForNewTask(); };
        ToolTip = "Left-click the circle to tick off, right-click to add a task";
        return host;
    }

    private void CompleteNext()
    {
        var next = TodoStore.NextOpen;
        if (next is null) { PromptForNewTask(); return; }

        next.Done = true;
        TodoStore.Save();
        Refresh();
    }

    private void PromptForNewTask()
    {
        var text = TextPrompt.Show("New task", "What needs doing?");
        if (string.IsNullOrWhiteSpace(text)) return;

        TodoStore.Add(text.Trim());
        Refresh();
    }

    protected override void Refresh()
    {
        var next = TodoStore.NextOpen;
        int total = TodoStore.Items.Count;
        int done = total - TodoStore.OpenCount;

        _ring.TrackBrush = ThemeManager.Brush(ThemeManager.ForegroundFaint);
        _ring.ValueBrush = ThemeManager.Brush(ThemeManager.Accent);
        _ring.TextBrush = ThemeManager.Brush(ThemeManager.Foreground);
        _ring.Value = total == 0 ? 0 : (double)done / total;
        _ring.Text = TodoStore.OpenCount.ToString();

        _text.Text = next?.Text ?? "All done";
        _check.Visibility = next is null ? Visibility.Collapsed : Visibility.Visible;
    }
}

/// <summary>Your latest note, one click from editing.</summary>
public sealed class NotesWidget : Widget
{
    private TextBlock _preview = null!;

    protected override TickRate Rate => TickRate.Slow;

    protected override UIElement Build()
    {
        var icon = new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24)),
            Child = Glyph("", 11, ThemeManager.Foreground)
        };
        ((TextBlock)icon.Child).Foreground = Brushes.Black;

        var title = Label("Notes", UI.CaptionSize, ThemeManager.ForegroundFaint);
        _preview = Label("Click to write", UI.BodySize, ThemeManager.Foreground, FontWeights.SemiBold);
        _preview.MaxWidth = 130;

        var host = Row(7, icon, Column(title, _preview));
        host.Cursor = Cursors.Hand;
        host.Background = Brushes.Transparent;
        host.MouseLeftButtonUp += (_, _) => OpenNotes();
        return host;
    }

    private void OpenNotes()
    {
        try
        {
            if (!File.Exists(AppPaths.NotesFile)) File.WriteAllText(AppPaths.NotesFile, "");
            Launcher.Open(AppPaths.NotesFile);
        }
        catch (IOException ex) { AppPaths.Log($"Notes open failed: {ex.Message}"); }
    }

    protected override void Refresh()
    {
        try
        {
            if (!File.Exists(AppPaths.NotesFile)) { _preview.Text = "Click to write"; return; }

            string first = File.ReadLines(AppPaths.NotesFile).FirstOrDefault(l => l.Trim().Length > 0) ?? "";
            _preview.Text = first.Length == 0 ? "Click to write" : first.Trim();
        }
        catch (IOException) { _preview.Text = "Click to write"; }
    }
}

/// <summary>Shared behaviour for the countdown-style widgets.</summary>
public abstract class CountdownWidget : Widget
{
    private TextBlock _time = null!, _caption = null!, _playGlyph = null!;
    private Border _frame = null!;

    protected TimeSpan Remaining { get; set; }
    protected bool Running { get; private set; }
    private DateTime _endsAt;

    protected abstract TimeSpan DefaultLength { get; }
    protected abstract string CaptionText { get; }
    protected abstract string AccentKey { get; }

    protected override TickRate Rate => TickRate.Fast;

    protected override UIElement Build()
    {
        Remaining = DefaultLength;

        _caption = Label(CaptionText, UI.CaptionSize, AccentKey, FontWeights.SemiBold);
        _time = Label(Format(Remaining), 17, ThemeManager.Foreground, FontWeights.Bold);
        _playGlyph = Glyph("", 11, ThemeManager.Foreground);

        var play = NowPlayingWidget.ControlButton(_playGlyph, Toggle);
        play.Background = ThemeManager.Brush(AccentKey);
        ((TextBlock)play.Child).Foreground = Brushes.White;

        var reset = NowPlayingWidget.ControlButton(Glyph("", 10, ThemeManager.ForegroundMuted), Reset);

        _frame = new Border
        {
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1.3),
            Padding = new Thickness(8, 2, 5, 2),
            Child = Row(8, Column(_caption, _time), play, reset)
        };
        _frame.BorderBrush = Brushes.Transparent;

        return _frame;
    }

    private void Toggle()
    {
        Running = !Running;
        if (Running) _endsAt = DateTime.UtcNow + Remaining;
        Refresh();
    }

    protected virtual void Reset()
    {
        Running = false;
        Remaining = DefaultLength;
        Refresh();
    }

    protected virtual void OnFinished() { }

    protected override void Refresh()
    {
        if (Running)
        {
            Remaining = _endsAt - DateTime.UtcNow;
            if (Remaining <= TimeSpan.Zero)
            {
                Remaining = TimeSpan.Zero;
                Running = false;
                OnFinished();
            }
        }

        _time.Text = Format(Remaining);
        _playGlyph.Text = Running ? "" : "";
        _frame.BorderBrush = Running ? ThemeManager.Brush(AccentKey) : Brushes.Transparent;
        _caption.Text = CaptionText;
    }

    protected static string Format(TimeSpan span) =>
        span.TotalHours >= 1
            ? $"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}"
            : $"{span.Minutes:00}:{span.Seconds:00}";
}

/// <summary>Focus rounds and breaks you start and skip from the bar.</summary>
public sealed class PomodoroWidget : CountdownWidget
{
    private static readonly TimeSpan FocusLength = TimeSpan.FromMinutes(25);
    private static readonly TimeSpan BreakLength = TimeSpan.FromMinutes(5);

    private int _round = 1;
    private bool _onBreak;

    protected override TimeSpan DefaultLength => _onBreak ? BreakLength : FocusLength;
    protected override string CaptionText => _onBreak ? $"Break  {_round}/4" : $"Focus  {_round}/4";
    protected override string AccentKey => _onBreak ? ThemeManager.Positive : ThemeManager.Danger;

    protected override void OnFinished()
    {
        if (_onBreak)
        {
            _onBreak = false;
            _round = _round % 4 + 1;
        }
        else
        {
            _onBreak = true;
        }

        Remaining = DefaultLength;
        SystemSounds();
    }

    protected override void Reset()
    {
        _onBreak = false;
        _round = 1;
        base.Reset();
    }

    private static void SystemSounds()
    {
        try { System.Media.SystemSounds.Asterisk.Play(); }
        catch (InvalidOperationException) { }
    }
}

/// <summary>A countdown that starts in one click.</summary>
public sealed class TimerWidget : CountdownWidget
{
    protected override TimeSpan DefaultLength => TimeSpan.FromMinutes(1);
    protected override string CaptionText => "Timer";
    protected override string AccentKey => ThemeManager.Accent;

    protected override void OnFinished()
    {
        try { System.Media.SystemSounds.Exclamation.Play(); }
        catch (InvalidOperationException) { }
    }
}

/// <summary>Start, pause and lap from the bar.</summary>
public sealed class StopwatchWidget : Widget
{
    private readonly System.Diagnostics.Stopwatch _watch = new();
    private TextBlock _time = null!, _glyph = null!;

    protected override TickRate Rate => TickRate.Fast;

    protected override UIElement Build()
    {
        var caption = Label("Stopwatch", UI.CaptionSize, ThemeManager.Warning, FontWeights.SemiBold);
        _time = Label("0:00", 17, ThemeManager.Foreground, FontWeights.Bold);
        _glyph = Glyph("", 11, ThemeManager.Foreground);

        var play = NowPlayingWidget.ControlButton(_glyph, () =>
        {
            if (_watch.IsRunning) _watch.Stop(); else _watch.Start();
            Refresh();
        });
        play.Background = ThemeManager.Brush(ThemeManager.Warning);
        ((TextBlock)play.Child).Foreground = Brushes.Black;

        var reset = NowPlayingWidget.ControlButton(
            Glyph("", 10, ThemeManager.ForegroundMuted),
            () => { _watch.Reset(); Refresh(); });

        return Row(8, Column(caption, _time), play, reset);
    }

    protected override void Refresh()
    {
        var elapsed = _watch.Elapsed;
        _time.Text = elapsed.TotalHours >= 1
            ? $"{(int)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}"
            : $"{elapsed.Minutes}:{elapsed.Seconds:00}";
        _glyph.Text = _watch.IsRunning ? "" : "";
    }
}

/// <summary>Today's time in front of the PC, hour by hour.</summary>
public sealed class ScreenTimeWidget : Widget
{
    private TextBlock _total = null!;
    private BarChart _hours = null!;

    protected override TickRate Rate => TickRate.Normal;

    protected override UIElement Build()
    {
        var icon = Glyph("", 13, ThemeManager.Accent);
        var caption = Label("Screen Time", UI.CaptionSize, ThemeManager.ForegroundFaint);
        _total = Label("0m", UI.BigSize, ThemeManager.Foreground, FontWeights.Bold);
        _hours = new BarChart(24, 2, 1, 18, ThemeManager.Brush(ThemeManager.Accent));

        var host = Row(8, icon, Column(caption, _total), _hours);
        host.Cursor = Cursors.Hand;
        host.Background = Brushes.Transparent;
        host.MouseLeftButtonUp += (_, _) => ShowBreakdown();
        return host;
    }

    private void ShowBreakdown()
    {
        var top = Context.ScreenTime.TopAppsToday(10);
        string body = top.Count == 0
            ? "Nothing recorded yet today."
            : string.Join(Environment.NewLine,
                top.Select(kv => $"{kv.Key,-24} {ScreenTimeService.FormatDuration(kv.Value)}"));

        MessageBox.Show(body, "Screen time today", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    protected override void Refresh()
    {
        var today = Context.ScreenTime.Today;
        _total.Text = ScreenTimeService.FormatDuration(today.TotalSeconds);
        _hours.SetValues(today.Hours.Select(h => (double)h).ToList());
    }
}
