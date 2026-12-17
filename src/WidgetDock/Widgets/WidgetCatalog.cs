using WidgetDock.Widgets.Groups;

namespace WidgetDock.Widgets;

public sealed record WidgetDescriptor(
    string Id,
    string Name,
    string Group,
    string Description,
    Func<Widget> Create);

/// <summary>
/// Every widget the dock knows about. Adding one is a single entry here plus a
/// class — there is no registration file and no plugin loader to satisfy.
/// </summary>
public static class WidgetCatalog
{
    public const string Clocks = "Clocks";
    public const string Productivity = "Productivity";
    public const string System = "System";
    public const string AppsAndFiles = "Apps & Files";
    public const string MediaAndAudio = "Media & Audio";
    public const string Ai = "AI";
    public const string Weather = "Weather";
    public const string OnlineAndMail = "Online & Mail";

    public static IReadOnlyList<WidgetDescriptor> All { get; } = new List<WidgetDescriptor>
    {
        // ------------------------------------------------------------ Clocks
        new("clock", "Clock", Clocks,
            "The time with dimmed seconds, and today's date underneath.",
            () => new ClockWidget()),
        new("date", "Date", Clocks,
            "Today's date on its own.",
            () => new DateWidget()),
        new("clock-flip", "Flip clock", Clocks,
            "Split-flap digits, each on its own tile.",
            () => new FlipClockWidget()),
        new("clock-analog", "Analog clock", Clocks,
            "A round face with hour, minute and second hands.",
            () => new AnalogClockWidget()),
        new("clock-world", "World clocks", Clocks,
            "Several cities side by side; set them in settings.json.",
            () => new WorldClockWidget()),

        // ------------------------------------------------------------ System
        new("cpu", "CPU", System,
            "Processor load as a ring.",
            () => new CpuRingWidget()),
        new("ram", "RAM", System,
            "Memory in use as a ring.",
            () => new RamRingWidget()),
        new("cpu-ram", "CPU and RAM", System,
            "Both loads as labelled bars.",
            () => new CpuRamWidget()),
        new("network", "Network", System,
            "Download and upload speed with a live chart.",
            () => new NetworkWidget()),
        new("battery", "Battery", System,
            "Charge level as a filling gauge, with the charging state.",
            () => new BatteryWidget()),
        new("battery-ring", "Battery ring", System,
            "The charge as a ring round the number.",
            () => new BatteryRingWidget()),
        new("top-cpu", "Top CPU", System,
            "The three apps using the most CPU right now.",
            () => new TopCpuWidget()),
        new("top-ram", "Top RAM", System,
            "The three apps holding the most memory.",
            () => new TopRamWidget()),
        new("disk", "Disk", System,
            "Space used on the system drive.",
            () => new DiskWidget()),
        new("uptime", "Uptime", System,
            "How long since the last restart.",
            () => new UptimeWidget()),
        new("toggles", "Quick toggles", System,
            "Shortcuts to the network, Bluetooth and settings pages.",
            () => new QuickTogglesWidget()),

        // ----------------------------------------------------- Apps & Files
        new("apps", "Apps", AppsAndFiles,
            "Your pinned apps and every open window.",
            () => new AppsWidget()),
        new("start", "Start and search", AppsAndFiles,
            "The Start button, search, and File Explorer.",
            () => new StartWidget()),

        // --------------------------------------------------- Media & Audio
        new("now-playing", "Now playing", MediaAndAudio,
            "Cover art, title and full controls for the current track.",
            () => new NowPlayingWidget()),
        new("now-playing-compact", "Now playing (compact)", MediaAndAudio,
            "Title and play/pause in a smaller card.",
            () => new NowPlayingCompactWidget()),
        new("now-playing-mini", "Now playing mini", MediaAndAudio,
            "One round play button with the track's progress.",
            () => new NowPlayingMiniWidget()),
        new("now-playing-bar", "Now playing bar", MediaAndAudio,
            "The track with a progress bar and skip.",
            () => new NowPlayingBarWidget()),
        new("volume", "Volume", MediaAndAudio,
            "Volume for your current output device, with its name.",
            () => new VolumeWidget()),
        new("microphone", "Microphone", MediaAndAudio,
            "Mute your microphone and mute the sound, in one place.",
            () => new MicrophoneWidget()),

        // ----------------------------------------------------- Productivity
        new("todos", "Todos", Productivity,
            "Your next open task with a progress ring; tick it off from the dock.",
            () => new TodosWidget()),
        new("notes", "Notes", Productivity,
            "Your latest note, one click from editing.",
            () => new NotesWidget()),
        new("pomodoro", "Pomodoro", Productivity,
            "Focus rounds and breaks you start and skip from the bar.",
            () => new PomodoroWidget()),
        new("timer", "Timer", Productivity,
            "A countdown that starts in one click.",
            () => new TimerWidget()),
        new("stopwatch", "Stopwatch", Productivity,
            "Start, pause and reset from the bar.",
            () => new StopwatchWidget()),
        new("screen-time", "Screen time", Productivity,
            "Today's time in front of the PC, hour by hour. Kept on this PC.",
            () => new ScreenTimeWidget()),

        // ----------------------------------------------------------- Weather
        new("weather", "Weather", Weather,
            "Current conditions and today's high and low, from Open-Meteo.",
            () => new WeatherWidget()),

        // ---------------------------------------------------------------- AI
        new("ai-usage", "AI usage", Ai,
            "Usage limits from your signed-in Codex and Claude Code accounts.",
            () => new AiUsageWidget()),

        // --------------------------------------------------- Online & Mail
        new("net-status", "Connection", OnlineAndMail,
            "Whether you are online, and how fast the link replies.",
            () => new NetStatusWidget()),
    };

    private static readonly Dictionary<string, WidgetDescriptor> ById =
        All.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);

    public static WidgetDescriptor? Find(string id) =>
        ById.TryGetValue(id, out var descriptor) ? descriptor : null;

    public static IEnumerable<IGrouping<string, WidgetDescriptor>> ByGroup() =>
        All.GroupBy(d => d.Group);
}
