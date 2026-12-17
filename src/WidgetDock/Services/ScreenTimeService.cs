using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Threading;
using static WidgetDock.Interop.NativeMethods;

namespace WidgetDock.Services;

public sealed class DayUsage
{
    /// <summary>Seconds per app, keyed by executable name.</summary>
    public Dictionary<string, int> Apps { get; set; } = new();

    /// <summary>Seconds per hour of the day, 0-23.</summary>
    public int[] Hours { get; set; } = new int[24];

    [JsonIgnore]
    public int TotalSeconds => Hours.Sum();
}

/// <summary>
/// Screen time, measured by sampling the foreground window. Everything stays in
/// a JSON file on this PC; nothing is uploaded anywhere.
/// </summary>
public sealed class ScreenTimeService : IDisposable
{
    private const int SampleSeconds = 5;
    private const int IdleThresholdSeconds = 90;

    private readonly DispatcherTimer _timer;
    private Dictionary<string, DayUsage> _days = new();
    private DateTime _lastSave = DateTime.MinValue;
    private bool _dirty;

    public event EventHandler? Updated;

    public ScreenTimeService()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(SampleSeconds)
        };
        _timer.Tick += (_, _) => Sample();
    }

    public DayUsage Today => Get(DateTime.Today);

    public DayUsage Get(DateTime date) =>
        _days.TryGetValue(Key(date), out var usage) ? usage : new DayUsage();

    public List<KeyValuePair<string, int>> TopAppsToday(int count) =>
        Today.Apps.OrderByDescending(kv => kv.Value).Take(count).ToList();

    public void Start()
    {
        Load();
        _timer.Start();
    }

    private void Sample()
    {
        if (IsIdle()) return;

        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return;

        string? path = GetProcessPath(fg);
        if (path is null) return;

        string app = Path.GetFileNameWithoutExtension(path);
        if (string.IsNullOrWhiteSpace(app)) return;

        var usage = _days.TryGetValue(Key(DateTime.Today), out var existing)
            ? existing
            : _days[Key(DateTime.Today)] = new DayUsage();

        usage.Apps[app] = usage.Apps.GetValueOrDefault(app) + SampleSeconds;
        usage.Hours[DateTime.Now.Hour] += SampleSeconds;
        _dirty = true;

        Updated?.Invoke(this, EventArgs.Empty);

        if ((DateTime.UtcNow - _lastSave).TotalSeconds >= 60) Save();
    }

    private static bool IsIdle()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref info)) return false;

        ulong idleMs = GetTickCount64() - info.dwTime;
        return idleMs > IdleThresholdSeconds * 1000UL;
    }

    private static string Key(DateTime date) => date.ToString("yyyy-MM-dd");

    private void Load()
    {
        try
        {
            if (!File.Exists(AppPaths.ScreenTimeFile)) return;

            var loaded = JsonSerializer.Deserialize<Dictionary<string, DayUsage>>(
                File.ReadAllText(AppPaths.ScreenTimeFile));

            if (loaded is null) return;

            // Keep the last 90 days; the dock only ever shows recent history.
            string cutoff = Key(DateTime.Today.AddDays(-90));
            _days = loaded.Where(kv => string.CompareOrdinal(kv.Key, cutoff) >= 0)
                          .ToDictionary(kv => kv.Key, kv => kv.Value);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            AppPaths.Log($"Screen time load failed: {ex.Message}");
        }
    }

    public void Save()
    {
        if (!_dirty) return;

        try
        {
            File.WriteAllText(AppPaths.ScreenTimeFile,
                JsonSerializer.Serialize(_days, new JsonSerializerOptions { WriteIndented = false }));
            _lastSave = DateTime.UtcNow;
            _dirty = false;
        }
        catch (IOException ex)
        {
            AppPaths.Log($"Screen time save failed: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        Save();
    }

    public static string FormatDuration(int seconds)
    {
        var span = TimeSpan.FromSeconds(seconds);
        return span.TotalHours >= 1
            ? $"{(int)span.TotalHours}h {span.Minutes}m"
            : $"{span.Minutes}m";
    }
}
