using System.Net.Http;
using System.Text.Json;

namespace WidgetDock.Services;

public sealed record WeatherSnapshot(
    double TemperatureC, double HighC, double LowC, int WeatherCode, string Description, string Glyph);

/// <summary>
/// Current conditions from Open-Meteo. No API key, no account, and the only
/// thing that leaves the machine is a latitude and longitude the user set.
/// </summary>
public sealed class WeatherService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };

    public WeatherSnapshot? Current { get; private set; }
    public string? LastError { get; private set; }

    public event EventHandler? Updated;

    public async Task RefreshAsync(double latitude, double longitude, bool fahrenheit)
    {
        string url =
            "https://api.open-meteo.com/v1/forecast" +
            $"?latitude={latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
            $"&longitude={longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
            "&current=temperature_2m,weather_code" +
            "&daily=temperature_2m_max,temperature_2m_min" +
            "&forecast_days=1&timezone=auto" +
            (fahrenheit ? "&temperature_unit=fahrenheit" : "");

        try
        {
            using var response = await Http.GetAsync(url);
            response.EnsureSuccessStatusCode();

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = doc.RootElement;

            var current = root.GetProperty("current");
            double temp = current.GetProperty("temperature_2m").GetDouble();
            int code = current.GetProperty("weather_code").GetInt32();

            var daily = root.GetProperty("daily");
            double high = daily.GetProperty("temperature_2m_max")[0].GetDouble();
            double low = daily.GetProperty("temperature_2m_min")[0].GetDouble();

            Current = new WeatherSnapshot(temp, high, low, code, Describe(code), Glyph(code));
            LastError = null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            LastError = ex.Message;
            AppPaths.Log($"Weather refresh failed: {ex.Message}");
        }

        Updated?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>WMO weather interpretation codes.</summary>
    private static string Describe(int code) => code switch
    {
        0 => "Clear",
        1 => "Mainly clear",
        2 => "Partly cloudy",
        3 => "Overcast",
        45 or 48 => "Fog",
        51 or 53 or 55 => "Drizzle",
        56 or 57 => "Freezing drizzle",
        61 or 63 or 65 => "Rain",
        66 or 67 => "Freezing rain",
        71 or 73 or 75 => "Snow",
        77 => "Snow grains",
        80 or 81 or 82 => "Showers",
        85 or 86 => "Snow showers",
        95 => "Thunderstorm",
        96 or 99 => "Thunderstorm, hail",
        _ => "Unknown"
    };

    private static string Glyph(int code) => code switch
    {
        0 or 1 => "",           // sun
        2 => "",                // sun behind cloud
        3 or 45 or 48 => "",    // cloud
        >= 51 and <= 67 => "",  // rain
        >= 71 and <= 77 or 85 or 86 => "", // snow
        >= 80 and <= 82 => "",
        >= 95 => "",            // thunderstorm
        _ => ""
    };
}
