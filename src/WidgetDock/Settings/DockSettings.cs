using System.Text.Json;
using System.Text.Json.Serialization;
using WidgetDock.Interop;

namespace WidgetDock.Settings;

public enum DockTheme { Glass, Dark, Light }

/// <summary>Where the percentage sits next to the battery icon, if at all.</summary>
public enum BatteryLabel { Left, Right, Hidden }

/// <summary>
/// Everything the user can change, in one JSON file. No registry keys, so
/// uninstalling the app leaves nothing behind but this folder.
/// </summary>
public sealed class DockSettings
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public DockEdge Edge { get; set; } = DockEdge.Bottom;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TaskbarMode TaskbarMode { get; set; } = TaskbarMode.AutoHide;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public DockTheme Theme { get; set; } = DockTheme.Glass;

    /// <summary>Dock height in DIPs.</summary>
    public int WidthPercent { get; set; } = 100;
    public double Height { get; set; } = 54;

    /// <summary>Corner radius of each widget card.</summary>
    public double CardRadius { get; set; } = 11;

    /// <summary>Gap between cards, in DIPs.</summary>
    public double CardGap { get; set; } = 6;

    /// <summary>Step aside when a fullscreen game or video covers the display.</summary>
    public bool HideOnFullscreen { get; set; } = true;

    /// <summary>
    /// Hide the dock from screen recorders and screenshots. Off by default so
    /// you can capture your own dock; the glass layer will need it on.
    /// </summary>
    public bool ExcludeFromScreenCapture { get; set; }

    /// <summary>Which monitor to dock to, as an index into the screen list.</summary>
    public int MonitorIndex { get; set; }

    public bool ConnectCodex { get; set; }
    public bool ShowSeconds { get; set; } = true;
    public bool TwentyFourHourClock { get; set; } = true;

    /// <summary>Percentage to the left of the battery icon, the right, or not at all.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public BatteryLabel BatteryNumber { get; set; } = BatteryLabel.Left;

    /// <summary>Weather location. Open-Meteo is only called once these are set.</summary>
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string LocationName { get; set; } = "";
    public bool Fahrenheit { get; set; }

    /// <summary>Find the location by itself instead of waiting to be told.</summary>
    public bool AutoLocation { get; set; } = true;

    /// <summary>
    /// If Windows location services are off or refused, fall back to looking the
    /// location up from this machine's public IP address. Set false to keep the
    /// weather strictly manual.
    /// </summary>
    public bool AllowIpLocation { get; set; } = true;

    /// <summary>When the location was last worked out, so it is not redone hourly.</summary>
    public DateTime? LocationResolvedUtc { get; set; }

    /// <summary>IANA or Windows time zone ids shown by the world clock widget.</summary>
    public List<string> WorldClocks { get; set; } = new() { "GMT Standard Time", "Eastern Standard Time", "Tokyo Standard Time" };

    public List<string> Left { get; set; } = new() { "battery", "volume" };
    public List<string> Center { get; set; } = new() { "apps" };
    public List<string> Right { get; set; } = new() { "cpu-ram", "network", "weather", "clock" };

    // ------------------------------------------------------------- storage

    public static DockSettings Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
            {
                var loaded = JsonSerializer.Deserialize<DockSettings>(
                    File.ReadAllText(AppPaths.SettingsFile), SerializerOptions);
                if (loaded is not null) return loaded;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            AppPaths.Log($"Settings load failed, using defaults: {ex.Message}");
        }

        var fresh = new DockSettings();
        fresh.Save();
        return fresh;
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(AppPaths.SettingsFile, JsonSerializer.Serialize(this, SerializerOptions));
        }
        catch (IOException ex)
        {
            AppPaths.Log($"Settings save failed: {ex.Message}");
        }
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public List<string> Zone(DockZone zone) => zone switch
    {
        DockZone.Left => Left,
        DockZone.Center => Center,
        _ => Right
    };
}

public enum DockZone { Left, Center, Right }
