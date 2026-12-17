using System.Net.NetworkInformation;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WidgetDock.Services;
using WidgetDock.Theme;
using WidgetDock.Widgets.Controls;

namespace WidgetDock.Widgets.Groups;

/// <summary>
/// Current conditions and today's high and low, for wherever this PC is.
///
/// The location is worked out on first run: Windows location services first,
/// then a lookup by public IP if that is off. Click the widget to re-detect,
/// type coordinates by hand, or switch units.
/// </summary>
public sealed class WeatherWidget : Widget
{
    /// <summary>Re-check where we are about once a week, not on every tick.</summary>
    private static readonly TimeSpan LocationLifetime = TimeSpan.FromDays(7);

    private TextBlock _glyph = null!, _temperature = null!, _range = null!;
    private bool _locating;
    private bool _requested;

    protected override TickRate Rate => TickRate.Slow;

    protected override UIElement Build()
    {
        _glyph = Glyph("", 16, ThemeManager.Accent);
        _temperature = Label("--", UI.BigSize, ThemeManager.Foreground, FontWeights.SemiBold);
        _range = Label("", 9, ThemeManager.ForegroundFaint);

        Context.Weather.Updated += OnWeatherUpdated;
        Unloaded += (_, _) => Context.Weather.Updated -= OnWeatherUpdated;

        var host = Row(7, _glyph, Column(_temperature, _range));
        host.Cursor = Cursors.Hand;
        host.Background = Brushes.Transparent;
        host.MouseLeftButtonUp += (_, e) => { e.Handled = true; ShowMenu(host); };
        return host;
    }

    private void OnWeatherUpdated(object? sender, EventArgs e) => Paint();

    private void ShowMenu(FrameworkElement anchor)
    {
        var settings = Context.Settings;

        var menu = new ContextMenu { PlacementTarget = anchor };
        menu.Items.Add(MenuItem_("Detect my location now", () => _ = DetectAsync(announce: true)));
        menu.Items.Add(MenuItem_("Set location by hand…", SetLocationByHand));
        menu.Items.Add(new Separator());

        var auto = new MenuItem
        {
            Header = "Detect automatically",
            IsCheckable = true,
            IsChecked = settings.AutoLocation
        };
        auto.Click += (_, _) =>
        {
            settings.AutoLocation = auto.IsChecked;
            settings.Save();
            if (settings.AutoLocation) _ = DetectAsync();
        };
        menu.Items.Add(auto);

        var units = new MenuItem
        {
            Header = "Fahrenheit",
            IsCheckable = true,
            IsChecked = settings.Fahrenheit
        };
        units.Click += (_, _) =>
        {
            settings.Fahrenheit = units.IsChecked;
            settings.Save();
            Refresh();
        };
        menu.Items.Add(units);

        menu.IsOpen = true;
    }

    private static MenuItem MenuItem_(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }

    private void SetLocationByHand()
    {
        var settings = Context.Settings;
        string current = settings.Latitude is { } lat && settings.Longitude is { } lon
            ? $"{lat}, {lon}"
            : "";

        string? entered = TextPrompt.Show("Weather location",
            "Latitude, longitude  (for example  51.5, -0.12)", current);

        if (string.IsNullOrWhiteSpace(entered)) return;

        var parsed = LocationService.Parse(entered);
        if (parsed is null)
        {
            MessageBox.Show("Could not read that as a latitude and longitude.",
                "Weather location", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Store(parsed);
        // Typed in by hand means stop guessing.
        settings.AutoLocation = false;
        settings.Save();
        Refresh();
    }

    private async Task DetectAsync(bool announce = false)
    {
        if (_locating) return;
        _locating = true;

        _temperature.Text = "…";
        _range.Text = "locating";

        try
        {
            var found = await LocationService.ResolveAsync(Context.Settings.AllowIpLocation);

            if (found is null)
            {
                string reason = LocationService.LastError ?? "Could not work out where you are.";
                _temperature.Text = "Set";
                _range.Text = "location";
                ToolTip = reason + "\nClick to set it by hand.";

                if (announce)
                    MessageBox.Show(reason + "\n\nTurn on Settings ▸ Privacy ▸ Location, " +
                                    "or set the coordinates by hand.",
                        "WidgetDock", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Store(found);
            await Context.Weather.RefreshAsync(found.Latitude, found.Longitude, Context.Settings.Fahrenheit);
        }
        finally
        {
            _locating = false;
        }
    }

    private void Store(GeoLocation location)
    {
        var settings = Context.Settings;
        settings.Latitude = location.Latitude;
        settings.Longitude = location.Longitude;
        settings.LocationName = location.Name;
        settings.LocationResolvedUtc = DateTime.UtcNow;
        settings.Save();

        AppPaths.Log($"Weather location set from {location.Source}" +
                     (string.IsNullOrEmpty(location.Name) ? "." : $": {location.Name}."));
    }

    protected override void Refresh()
    {
        var settings = Context.Settings;

        if (settings.Latitude is not { } lat || settings.Longitude is not { } lon)
        {
            if (settings.AutoLocation)
            {
                _ = DetectAsync();
            }
            else
            {
                _temperature.Text = "Set";
                _range.Text = "location";
                ToolTip = "Click to set your location";
            }
            return;
        }

        // A laptop moves. Re-check now and then, but never on every tick.
        bool stale = settings.LocationResolvedUtc is null ||
                     DateTime.UtcNow - settings.LocationResolvedUtc > LocationLifetime;
        if (settings.AutoLocation && stale && !_locating) _ = DetectAsync();

        // Fire and forget: the service raises Updated when the call returns.
        _requested = true;
        _ = Context.Weather.RefreshAsync(lat, lon, settings.Fahrenheit);
        Paint();
    }

    private void Paint()
    {
        var snapshot = Context.Weather.Current;
        if (snapshot is null)
        {
            if (_requested) ToolTip = Context.Weather.LastError ?? "Fetching weather…";
            return;
        }

        string unit = Context.Settings.Fahrenheit ? "F" : "C";
        string place = string.IsNullOrWhiteSpace(Context.Settings.LocationName)
            ? ""
            : Context.Settings.LocationName + " - ";

        _glyph.Text = snapshot.Glyph;
        _temperature.Text = $"{snapshot.TemperatureC:0}°";
        _range.Text = $"H {snapshot.HighC:0}°  L {snapshot.LowC:0}°";
        ToolTip = $"{place}{snapshot.Description}, {snapshot.TemperatureC:0}°{unit}\nClick for location and units";
    }
}

public sealed class AiProviderUsage
{
    public string Name { get; set; } = "";
    public double Used { get; set; }
    public double Limit { get; set; } = 100;
    public string Window { get; set; } = "";
}

/// <summary>
/// Plan usage for AI tools, read from a local file you keep up to date.
///
/// Deliberately not scraped: the consumer plans have no public usage API, and
/// reading undocumented endpoints with a logged-in session is both fragile and
/// a licence question. Point this at your own exported numbers instead.
/// </summary>
public sealed class AiUsageWidget : Widget
{
    private readonly List<(TextBlock name, LevelBar bar, TextBlock value)> _rows = new();
    private TextBlock _empty = null!;
    private Grid _grid = null!;

    protected override TickRate Rate => TickRate.Slow;

    protected override UIElement Build()
    {
        _grid = new Grid();
        _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        for (int i = 0; i < 2; i++)
        {
            _grid.RowDefinitions.Add(new RowDefinition());

            var name = Label("", UI.CaptionSize, ThemeManager.ForegroundMuted);
            name.MinWidth = 44;

            var bar = new LevelBar(46, 4,
                ThemeManager.Brush(ThemeManager.Accent),
                ThemeManager.Brush(ThemeManager.AccentMuted));

            var value = Label("", UI.CaptionSize, ThemeManager.Foreground, FontWeights.SemiBold);
            value.MinWidth = 30;
            value.TextAlignment = TextAlignment.Right;

            Grid.SetRow(name, i); Grid.SetColumn(name, 0);
            Grid.SetRow(bar, i); Grid.SetColumn(bar, 2);
            Grid.SetRow(value, i); Grid.SetColumn(value, 4);
            _grid.Children.Add(name);
            _grid.Children.Add(bar);
            _grid.Children.Add(value);
            _rows.Add((name, bar, value));
        }

        _empty = Label("Set up AI usage", UI.CaptionSize, ThemeManager.ForegroundFaint);

        var host = new Grid();
        host.Children.Add(_grid);
        host.Children.Add(_empty);
        host.Cursor = Cursors.Hand;
        host.Background = Brushes.Transparent;
        host.MouseLeftButtonUp += (_, _) => OpenUsageFile();

        ToolTip = "Click to edit ai-usage.json";
        return host;
    }

    private static void OpenUsageFile()
    {
        try
        {
            if (!File.Exists(AppPaths.AiUsageFile))
            {
                var sample = new List<AiProviderUsage>
                {
                    new() { Name = "Claude", Used = 41, Limit = 100, Window = "Session" },
                    new() { Name = "ChatGPT", Used = 28, Limit = 100, Window = "Weekly" }
                };
                File.WriteAllText(AppPaths.AiUsageFile,
                    JsonSerializer.Serialize(sample, new JsonSerializerOptions { WriteIndented = true }));
            }

            Launcher.Open(AppPaths.AiUsageFile);
        }
        catch (IOException ex) { AppPaths.Log($"AI usage file failed: {ex.Message}"); }
    }

    protected override void Refresh()
    {
        List<AiProviderUsage> providers = new();
        try
        {
            if (File.Exists(AppPaths.AiUsageFile))
                providers = JsonSerializer.Deserialize<List<AiProviderUsage>>(
                    File.ReadAllText(AppPaths.AiUsageFile)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            AppPaths.Log($"AI usage read failed: {ex.Message}");
        }

        bool any = providers.Count > 0;
        _grid.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        _empty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;

        for (int i = 0; i < _rows.Count; i++)
        {
            if (i >= providers.Count)
            {
                _rows[i].name.Text = _rows[i].value.Text = "";
                _rows[i].bar.Visibility = Visibility.Hidden;
                continue;
            }

            var p = providers[i];
            double fraction = p.Limit > 0 ? Math.Clamp(p.Used / p.Limit, 0, 1) : 0;

            _rows[i].name.Text = string.IsNullOrWhiteSpace(p.Window) ? p.Name : p.Window;
            _rows[i].bar.Visibility = Visibility.Visible;
            _rows[i].bar.Value = fraction;
            _rows[i].bar.FillBrush = ThemeManager.Brush(fraction switch
            {
                >= 0.9 => ThemeManager.Danger,
                >= 0.7 => ThemeManager.Warning,
                _ => ThemeManager.Accent
            });
            _rows[i].value.Text = $"{fraction * 100:0}%";
        }
    }
}

/// <summary>Whether the machine is online, and how fast the link replies.</summary>
public sealed class NetStatusWidget : Widget
{
    private TextBlock _glyph = null!, _text = null!;

    protected override TickRate Rate => TickRate.Slow;

    protected override UIElement Build()
    {
        _glyph = Glyph("", 13, ThemeManager.Positive);
        _text = Label("...", UI.CaptionSize, ThemeManager.Foreground, FontWeights.SemiBold);
        return Row(6, _glyph, _text);
    }

    protected override void Refresh() => _ = PingAsync();

    private async Task PingAsync()
    {
        if (!NetworkInterface.GetIsNetworkAvailable())
        {
            Paint("", ThemeManager.Danger, "Offline", "No network adapter is connected");
            return;
        }

        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync("1.1.1.1", 2000);

            if (reply.Status == IPStatus.Success)
                Paint("", ThemeManager.Positive, $"{reply.RoundtripTime} ms",
                    $"Online - {reply.RoundtripTime} ms to 1.1.1.1");
            else
                Paint("", ThemeManager.Warning, "No reply", $"Ping status: {reply.Status}");
        }
        catch (Exception ex) when (ex is PingException or InvalidOperationException)
        {
            Paint("", ThemeManager.Warning, "Unknown", ex.Message);
        }
    }

    private void Paint(string glyph, string colourKey, string text, string tooltip)
    {
        _glyph.Text = glyph;
        _glyph.Foreground = ThemeManager.Brush(colourKey);
        _text.Text = text;
        ToolTip = tooltip;
    }
}
