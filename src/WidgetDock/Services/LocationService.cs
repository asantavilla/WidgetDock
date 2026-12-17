using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using Windows.Devices.Geolocation;

namespace WidgetDock.Services;

public sealed record GeoLocation(double Latitude, double Longitude, string Name, string Source);

/// <summary>
/// Works out roughly where this PC is, so the weather widget does not have to
/// be told.
///
/// Windows location services are tried first: the coordinates come from the
/// operating system and nothing leaves the machine to get them. Only if that is
/// switched off or refused does it fall back to a lookup by public IP address,
/// and that fallback can be turned off in settings.
/// </summary>
public static class LocationService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public static string? LastError { get; private set; }

    public static async Task<GeoLocation?> ResolveAsync(bool allowIpFallback)
    {
        LastError = null;

        var fromWindows = await TryWindowsAsync();
        if (fromWindows is not null) return fromWindows;

        if (!allowIpFallback)
        {
            LastError ??= "Windows location is off, and the IP fallback is disabled.";
            return null;
        }

        return await TryPublicIpAsync();
    }

    /// <summary>
    /// Ask Windows. Needs Settings ▸ Privacy ▸ Location to be on, both for the
    /// system and for desktop apps.
    /// </summary>
    private static async Task<GeoLocation?> TryWindowsAsync()
    {
        try
        {
            var access = await Geolocator.RequestAccessAsync();
            if (access != GeolocationAccessStatus.Allowed)
            {
                LastError = "Windows location access is not granted.";
                return null;
            }

            // Coarse accuracy is plenty for weather and is far quicker to fix.
            var locator = new Geolocator { DesiredAccuracyInMeters = 3000 };
            var position = await locator.GetGeopositionAsync(
                maximumAge: TimeSpan.FromHours(1),
                timeout: TimeSpan.FromSeconds(12));

            var point = position.Coordinate.Point.Position;
            string name = position.CivicAddress?.City ?? "";

            return new GeoLocation(point.Latitude, point.Longitude, name, "Windows location");
        }
        catch (Exception ex)
        {
            LastError = $"Windows location failed: {ex.Message}";
            AppPaths.Log(LastError);
            return null;
        }
    }

    /// <summary>
    /// Fall back to a city-level lookup from the public IP address. The request
    /// itself is what reveals the address; no other data is sent.
    /// </summary>
    private static async Task<GeoLocation?> TryPublicIpAsync()
    {
        try
        {
            using var response = await Http.GetAsync("https://ipapi.co/json/");
            response.EnsureSuccessStatusCode();

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = doc.RootElement;

            if (!root.TryGetProperty("latitude", out var lat) ||
                !root.TryGetProperty("longitude", out var lon))
            {
                LastError = "The IP location service returned no coordinates.";
                return null;
            }

            string city = root.TryGetProperty("city", out var c) ? c.GetString() ?? "" : "";

            return new GeoLocation(lat.GetDouble(), lon.GetDouble(), city, "IP address");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            LastError = $"IP location failed: {ex.Message}";
            AppPaths.Log(LastError);
            return null;
        }
    }

    /// <summary>Parse a "51.5, -0.12" style string typed by the user.</summary>
    public static GeoLocation? Parse(string text)
    {
        var parts = text.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return null;

        return double.TryParse(parts[0], CultureInfo.InvariantCulture, out double lat) &&
               double.TryParse(parts[1], CultureInfo.InvariantCulture, out double lon) &&
               lat is >= -90 and <= 90 && lon is >= -180 and <= 180
            ? new GeoLocation(lat, lon, "", "Typed in")
            : null;
    }
}
